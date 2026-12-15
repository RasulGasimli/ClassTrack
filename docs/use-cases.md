# ClassTrack Use Cases

Five use cases cover the main flows of ClassTrack. Each one is shown in the live demo.
Demo accounts (password `Demo123!` for all): teacher `leyla@classtrack.local`, student `nigar@classtrack.local`.

| ID | Use case | Actor | Requirements |
|---|---|---|---|
| UC-1 | Sign in | Teacher or student | FR-01, FR-08 |
| UC-2 | Add a problem with AI tag suggestions | Teacher | FR-03, FR-09 |
| UC-3 | Assign homework to a group | Teacher | FR-04 |
| UC-4 | Mark a problem as completed | Student | FR-05, FR-06 |
| UC-5 | Review group progress with an AI summary | Teacher | FR-07, FR-10 |

---

## UC-1: Sign in

- **Actor:** Teacher or student
- **Goal:** Open the pages for their role with only their own data.
- **Precondition:** The user has an account.

**Main steps**
1. The user opens ClassTrack and enters email and password.
2. The server checks the password hash and returns a signed token with the user's role.
3. The app opens the teacher dashboard or the student dashboard, depending on the role.

**Error / alternative paths**
- **E1 – Wrong email or password:** the server answers 401 and the page shows "Email or password is incorrect." Nothing else is revealed.
- **E2 – Repeated failures:** 10 failed sign-ins for one account within 5 minutes send a Telegram alert (see monitoring).
- **E3 – Wrong role:** a student who calls a teacher endpoint gets 403 Forbidden.

**Result:** The user is signed in and sees only their own groups, problems, homework and progress.

---

## UC-2: Add a problem with AI tag suggestions

- **Actor:** Teacher
- **Goal:** Add a problem to the problem bank with correct topic tags, quickly.
- **Precondition:** The teacher is signed in.

**Main steps**
1. The teacher opens **Problems** and clicks **New problem**.
2. The teacher enters a title and description and clicks **Suggest tags (AI)**.
3. The server sends the text to Gemini, asking for tags from the existing tag list only.
4. The server checks the answer: valid JSON, 1–4 tags, every tag already exists. Invalid tags are dropped.
5. The suggested tags are pre-selected. The teacher approves or changes them and saves.

**Error / alternative paths**
- **A1 – AI unavailable or too slow (over 10 s):** the server returns a fallback (keyword matching on the text) marked "fallback", and the page says "AI is unavailable — check the suggested tags." The teacher can still pick tags by hand.
- **A2 – AI returns unknown tags or bad format:** the invalid part is removed; if nothing valid remains, the fallback is used.
- **E1 – Missing title or description:** the server answers 400 with the field errors and nothing is saved.

**Result:** The problem is saved with teacher-approved tags and can be found by tag or by search.

---

## UC-3: Assign homework to a group

- **Actor:** Teacher
- **Goal:** Give a group a set of problems with a deadline.
- **Precondition:** The teacher owns at least one group and has problems in the bank.

**Main steps**
1. The teacher opens **Homework** and clicks **New homework**.
2. The teacher enters a title, picks a group, picks problems and sets a due date.
3. The server checks that the group and all problems belong to this teacher and that the due date is in the future.
4. The homework is saved and appears for every student of the group.

**Error / alternative paths**
- **E1 – Due date in the past, no problems selected, or missing title:** 400 with the field errors.
- **E2 – Group or problem of another teacher:** 404; teachers can never assign to other teachers' groups.

**Result:** Students of the group see the new homework and its problems with the due date.

---

## UC-4: Mark a problem as completed

- **Actor:** Student
- **Goal:** Record that they solved an assigned problem.
- **Precondition:** The student is in a group with homework.

**Main steps**
1. The student opens **My homework** and sees each homework with its problems and due date.
2. The student ticks a problem as completed.
3. The server checks the problem belongs to that homework and the homework to one of the student's groups, then saves the completion.
4. The progress bar of the homework and the student's overall progress update.

**Error / alternative paths**
- **A1 – Undo:** unticking removes the completion.
- **E1 – Problem not in the student's homework:** 404; students can only mark their own assigned problems.
- **E2 – Already completed:** the request is accepted without creating a duplicate (unique key in the database).

**Result:** The completion is stored and counts toward the student's and the group's progress.

---

## UC-5: Review group progress with an AI summary

- **Actor:** Teacher
- **Goal:** See how a group is doing and who needs help.
- **Precondition:** The teacher owns the group.

**Main steps**
1. The teacher opens **Progress** and picks a group.
2. The page shows completion per student and per homework (completed / assigned problems).
3. The teacher clicks **Summarize with AI**.
4. The server sends only the numbers (no emails) to Gemini and checks the answer: plain text, under 600 characters, mentions no student who is not in the group.
5. The summary is shown under the table.

**Error / alternative paths**
- **A1 – No homework or no data yet:** the server answers "No homework data yet" without calling the AI.
- **A2 – AI unavailable or invalid answer:** a rule-based summary is built from the same numbers and marked "fallback".
- **E1 – Group of another teacher:** 404.

**Result:** The teacher sees the progress table and a short summary naming the strongest area and the students who are behind.
