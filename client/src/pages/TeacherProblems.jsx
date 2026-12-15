import { useCallback, useEffect, useState } from 'react'
import { api, ApiError, notify } from '../api'
import { EmptyState, ErrorBox, Field, Modal, PageHeader, Spinner, Tag } from '../components/ui'

// FR-03: the teacher's problem bank with tags and search.
export default function TeacherProblems() {
  const [problems, setProblems] = useState(null)
  const [tags, setTags] = useState([])
  const [search, setSearch] = useState('')
  const [tagFilter, setTagFilter] = useState('')
  const [error, setError] = useState(null)
  const [editing, setEditing] = useState(null)

  const load = useCallback(async () => {
    setError(null)
    try {
      const params = new URLSearchParams()
      if (search.trim()) params.set('search', search.trim())
      if (tagFilter) params.set('tag', tagFilter)
      const [p, t] = await Promise.all([api(`/problems?${params}`), api('/tags')])
      setProblems(p)
      setTags(t)
    } catch (err) {
      setError(err)
    }
  }, [search, tagFilter])

  // Search as you type, with a short pause.
  useEffect(() => {
    const timer = setTimeout(load, 250)
    return () => clearTimeout(timer)
  }, [load])

  async function remove(problem) {
    if (!window.confirm(`Delete "${problem.title}"?`)) return
    try {
      await api(`/problems/${problem.id}`, { method: 'DELETE' })
      notify('Problem deleted.')
      load()
    } catch (err) {
      notify(err.message, 'error')
    }
  }

  return (
    <>
      <PageHeader title="Problems" subtitle="Your problem bank. Tag problems so they are easy to find.">
        <button className="btn btn-primary" onClick={() => setEditing({})}>
          New problem
        </button>
      </PageHeader>

      <div className="toolbar">
        <input
          className="search"
          placeholder="Search title or description…"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <select value={tagFilter} onChange={(e) => setTagFilter(e.target.value)}>
          <option value="">All tags</option>
          {tags.map((t) => (
            <option key={t.id} value={t.name}>
              {t.name} ({t.problemCount})
            </option>
          ))}
        </select>
      </div>

      <ErrorBox error={error} onRetry={load} />
      {!problems && !error && <Spinner />}

      {problems && problems.length === 0 && (
        <EmptyState title="No problems found">
          {search || tagFilter ? 'Try another search or tag.' : 'Add your first problem.'}
        </EmptyState>
      )}

      {problems && problems.length > 0 && (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Problem</th>
                <th>Tags</th>
                <th className="num">In homework</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {problems.map((p) => (
                <tr key={p.id}>
                  <td>
                    <div className="strong">{p.title}</div>
                    <div className="muted small clamp">{p.description}</div>
                  </td>
                  <td>
                    <div className="tags">
                      {p.tags.map((t) => (
                        <Tag key={t.id} name={t.name} />
                      ))}
                      {p.tags.length === 0 && <span className="muted small">No tags</span>}
                    </div>
                  </td>
                  <td className="num">{p.usedInHomework}</td>
                  <td className="row-actions">
                    <button className="btn btn-small btn-ghost" onClick={() => setEditing(p)}>
                      Edit
                    </button>
                    <button className="btn btn-small btn-danger-ghost" onClick={() => remove(p)}>
                      Delete
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {editing && (
        <ProblemForm
          problem={editing.id ? editing : null}
          tags={tags}
          onTagCreated={(tag) => setTags([...tags, { ...tag, problemCount: 0 }])}
          onClose={() => setEditing(null)}
          onSaved={() => {
            setEditing(null)
            load()
          }}
        />
      )}
    </>
  )
}

function ProblemForm({ problem, tags, onTagCreated, onClose, onSaved }) {
  const isNew = !problem
  const [title, setTitle] = useState(problem?.title ?? '')
  const [description, setDescription] = useState(problem?.description ?? '')
  const [tagIds, setTagIds] = useState(problem?.tags.map((t) => t.id) ?? [])
  const [newTag, setNewTag] = useState('')
  const [errors, setErrors] = useState({})
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)
  const [ai, setAi] = useState(null) // { loading } or the last AI answer

  const toggleTag = (id) => setTagIds(tagIds.includes(id) ? tagIds.filter((x) => x !== id) : [...tagIds, id])

  async function addTag() {
    if (!newTag.trim()) return
    try {
      const tag = await api('/tags', { method: 'POST', body: { name: newTag } })
      onTagCreated(tag)
      setTagIds([...tagIds, tag.id])
      setNewTag('')
    } catch (err) {
      setErrors({ ...errors, newTag: err.details?.[0]?.message || err.message })
    }
  }

  // UC-2: ask the server for AI tag suggestions; the teacher approves them.
  async function suggestTags() {
    setAi({ loading: true })
    setErrors({})
    try {
      const result = await api('/ai/suggest-tags', { method: 'POST', body: { title, description } })
      setAi(result)
      if (result.tags.length) setTagIds(result.tags.map((t) => t.id))
    } catch (err) {
      setAi(null)
      if (err instanceof ApiError && err.details.length) setErrors(err.fieldErrors())
      else setMessage(err.message)
    }
  }

  async function submit(e) {
    e.preventDefault()
    setBusy(true)
    setErrors({})
    setMessage('')
    const body = { title, description, tagIds }
    try {
      if (isNew) await api('/problems', { method: 'POST', body })
      else await api(`/problems/${problem.id}`, { method: 'PUT', body })
      notify(isNew ? 'Problem added.' : 'Problem updated.')
      onSaved()
    } catch (err) {
      if (err instanceof ApiError && err.details.length) setErrors(err.fieldErrors())
      else setMessage(err.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={isNew ? 'New problem' : 'Edit problem'} onClose={onClose} wide>
      <form onSubmit={submit} noValidate className="form">
        {message && <div className="alert alert-error">{message}</div>}
        <Field label="Title" error={errors.title}>
          <input value={title} onChange={(e) => setTitle(e.target.value)} placeholder="Two Sum" />
        </Field>
        <Field label="Description" error={errors.description}>
          <textarea rows={5} value={description} onChange={(e) => setDescription(e.target.value)} />
        </Field>

        <div className="ai-row">
          <button type="button" className="btn btn-ai" onClick={suggestTags} disabled={ai?.loading}>
            {ai?.loading ? 'Asking AI…' : 'Suggest tags with AI'}
          </button>
          <span className="muted small">Uses the title and description. You can change the result.</span>
        </div>
        {ai && !ai.loading && (
          <div className={`alert ${ai.source === 'ai' ? 'alert-info' : 'alert-warn'}`}>
            <span>
              <span className={`badge ${ai.source === 'ai' ? 'badge-ai' : 'badge-warn'}`}>
                {ai.source === 'ai' ? 'AI' : 'Fallback'}
              </span>{' '}
              {ai.message}
            </span>
            <span className="small">{(ai.elapsedMs / 1000).toFixed(1)} s</span>
          </div>
        )}

        <Field label="Tags" error={errors.tagIds} hint="Click to select. Up to 6 tags.">
          <div className="tags tags-pick">
            {tags.map((t) => (
              <Tag key={t.id} name={t.name} active={tagIds.includes(t.id)} onClick={() => toggleTag(t.id)} />
            ))}
          </div>
        </Field>
        <div className="inline-add">
          <input
            placeholder="New tag, e.g. bit-manipulation"
            value={newTag}
            onChange={(e) => setNewTag(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') {
                e.preventDefault()
                addTag()
              }
            }}
          />
          <button type="button" className="btn btn-ghost" onClick={addTag}>
            Add tag
          </button>
        </div>
        {errors.newTag && <div className="field-error">{errors.newTag}</div>}

        <div className="modal-actions">
          <button type="button" className="btn btn-ghost" onClick={onClose}>
            Cancel
          </button>
          <button className="btn btn-primary" disabled={busy}>
            {busy ? 'Saving…' : isNew ? 'Add problem' : 'Save changes'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
