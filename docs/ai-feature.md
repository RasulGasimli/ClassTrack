# AI Feature: Tag Suggestions and Group Summary

ClassTrack uses Google Gemini (model set in `appsettings.json`, `Gemini:Model`) for two defined tasks inside use cases.

| Feature | Use case | Requirement | Endpoint |
|---|---|---|---|
| Suggest tags for a new problem | UC-2 | FR-09 | `POST /api/v1/ai/suggest-tags` |
| Summarize a group's progress | UC-5 | FR-10 | `POST /api/v1/ai/groups/{id}/summary` |

## Why this approach

- **A constrained task instead of a chat.** The AI only picks tags from the tags that already exist, or writes a short summary from numbers we give it. Both answers can be checked by code, and the teacher approves the tags before saving.
- **A hosted model through the backend.** Training our own classifier would need far more labelled problems than we have. One Gemini call with a clear prompt gives good tags without training, and the free tier is enough for a class.
- **Low temperature (0.2) and JSON output** for tags, so answers are stable and easy to parse.
- **The API key stays on the server.** The browser only calls our API. The key is stored in .NET user secrets (or an environment variable), never in the frontend or in Git.

## Output checks

**Tag suggestions** (`TagOutputValidator`):
1. The answer must be valid JSON with a `tags` list (code fences are removed first).
2. Every tag must already exist in the database; unknown tags are dropped.
3. Duplicates are removed; at most 4 tags are kept.
4. If no valid tag remains, the answer is rejected and the fallback is used.

**Group summary** (`GroupSummaryService.Validate`):
1. Plain text, not JSON; Markdown symbols are removed.
2. At most 600 characters.
3. No `@` (no email addresses).
4. Must name at least one real student of the group (guards against invented content).

## Fallbacks

| Situation | What happens |
|---|---|
| Gemini times out (15 s), returns an HTTP error, has no key, or the demo switch simulates an outage | Tags: keyword matching (`KeywordTagger`) suggests tags, marked **Fallback**; the teacher is told to check them. Summary: a rule-based summary is built from the same numbers, marked **Fallback**. |
| Gemini answers but fails the output checks | Same fallback as above. |
| Group has no homework or students | The summary says "No homework data yet" and the AI is not called. |

Every call is recorded in `AiMetrics` (success, response time, error) for monitoring: 3 failures in a row or a slow average send a Telegram alert.

## Evaluation

**Test set:** 20 programming problems that are not in the demo data, each with hand-chosen expected tags (`Services/Ai/TagEvaluation.cs`).
**How to run:** sign in as a teacher and call `POST /api/v1/ai/evaluate` (about 1 minute; a short pause between calls keeps under the free tier's rate limit).
**Metrics:**
- **Hit rate:** share of problems where at least one suggested tag is correct (failed calls count as misses).
- **Precision:** share of suggested tags that are correct.
- **Recall:** share of expected tags that were suggested.
- **Error rate:** share of AI calls that failed or gave an invalid answer (these would use the fallback).
- **Response time:** average, 95th percentile and maximum.

The keyword fallback is scored on the same set as a baseline.

### Results

Run on 15 December 2026, test set of 20 problems.

| Method | Answered | Hit rate | Precision | Recall | Error rate | Avg time | p95 time | Max time |
|---|---|---|---|---|---|---|---|---|
| **Gemini 3.5 Flash-Lite** (chosen) | 17 / 20 | 85% | **92.2%** | **86.3%** | 15% | **0.65 s** | 1.23 s | 1.91 s |
| Gemini Flash (latest), first try | 1 / 20 | 5% | — | — | 95% | 13.1 s | 15.1 s | 15.1 s |
| Keyword baseline (fallback) | 20 / 20 | 100% | 79.2% | 80.8% | 0% | ~0 ms | ~0 ms | ~0 ms |

**What the numbers show**

- **Model choice was measured.** The first model (`gemini-flash-latest`, a larger "thinking" model) timed out on 19 of 20 problems at our 15 s limit. Switching to Gemini 3.5 Flash-Lite, which is built for fast, simple tasks, cut the average response to 0.65 s.
- **When it answers, the AI is more accurate than keywords:** 92% of its tags are correct (vs 79%) and it finds 86% of the expected tags (vs 81%).
- **Every one of its 17 valid answers contained at least one correct tag.** The hit rate of 85% is lower than the baseline only because the 3 failed calls count as misses; in the app those 3 would get the keyword fallback, so the teacher always receives a suggestion.
- **Caveat:** the keyword list was written by us while building the test set, so the baseline's scores are optimistic; on new problems it would likely do worse.
- The 3 failures are counted in the error rate and are exactly what the AI-failure alert and the fallback are for.
