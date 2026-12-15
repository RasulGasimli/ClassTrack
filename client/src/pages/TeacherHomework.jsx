import { useCallback, useEffect, useMemo, useState } from 'react'
import { api, ApiError, formatDate, notify, relativeTime, toLocalInput } from '../api'
import { EmptyState, ErrorBox, Field, Modal, PageHeader, ProgressBar, Spinner, Tag } from '../components/ui'

// UC-3: teachers assign homework (problems + due date) to a group.
export default function TeacherHomework() {
  const [homework, setHomework] = useState(null)
  const [groups, setGroups] = useState([])
  const [problems, setProblems] = useState([])
  const [error, setError] = useState(null)
  const [editing, setEditing] = useState(null) // null = closed, {} = new, {id} = edit

  const load = useCallback(async () => {
    setError(null)
    try {
      const [h, g, p] = await Promise.all([api('/homework'), api('/groups'), api('/problems')])
      setHomework(h)
      setGroups(g)
      setProblems(p)
    } catch (err) {
      setError(err)
    }
  }, [])

  useEffect(() => {
    load()
  }, [load])

  async function remove(item) {
    if (!window.confirm(`Delete "${item.title}"? Students' completion records for it are deleted too.`)) return
    try {
      await api(`/homework/${item.id}`, { method: 'DELETE' })
      notify('Homework deleted.')
      load()
    } catch (err) {
      notify(err.message, 'error')
    }
  }

  const upcoming = (homework || []).filter((h) => !h.isOverdue)
  const past = (homework || []).filter((h) => h.isOverdue)

  return (
    <>
      <PageHeader title="Homework" subtitle="Assign problem sets to your groups and follow completion.">
        <button className="btn btn-primary" onClick={() => setEditing({})} disabled={!groups.length}>
          New homework
        </button>
      </PageHeader>

      <ErrorBox error={error} onRetry={load} />
      {!homework && !error && <Spinner />}

      {homework && homework.length === 0 && (
        <EmptyState title="No homework yet">Create your first homework to assign problems to a group.</EmptyState>
      )}

      {upcoming.length > 0 && (
        <section>
          <h2 className="section-title">Upcoming</h2>
          <div className="card-grid">
            {upcoming.map((h) => (
              <HomeworkCard key={h.id} item={h} onEdit={() => setEditing({ id: h.id })} onDelete={() => remove(h)} />
            ))}
          </div>
        </section>
      )}

      {past.length > 0 && (
        <section>
          <h2 className="section-title">Past due</h2>
          <div className="card-grid">
            {past.map((h) => (
              <HomeworkCard key={h.id} item={h} onEdit={() => setEditing({ id: h.id })} onDelete={() => remove(h)} />
            ))}
          </div>
        </section>
      )}

      {editing && (
        <HomeworkForm
          homeworkId={editing.id}
          groups={groups}
          problems={problems}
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

function HomeworkCard({ item, onEdit, onDelete }) {
  return (
    <article className="card">
      <div className="card-top">
        <span className="pill">{item.groupName}</span>
        {item.isOverdue ? <span className="badge badge-muted">Closed</span> : <span className="badge">Open</span>}
      </div>
      <h3 className="card-title">{item.title}</h3>
      {item.description && <p className="muted clamp">{item.description}</p>}
      <div className="meta-row">
        <span title={formatDate(item.dueDate)}>Due {relativeTime(item.dueDate)}</span>
        <span>
          {item.problemCount} problems · {item.studentCount} students
        </span>
      </div>
      <div className="progress-row">
        <ProgressBar percent={item.completionPercent} />
        <span className="progress-label">{item.completionPercent}%</span>
      </div>
      <div className="card-actions">
        <button className="btn btn-small btn-ghost" onClick={onEdit}>
          Edit
        </button>
        <button className="btn btn-small btn-danger-ghost" onClick={onDelete}>
          Delete
        </button>
      </div>
    </article>
  )
}

function HomeworkForm({ homeworkId, groups, problems, onClose, onSaved }) {
  const isNew = !homeworkId
  const inAWeek = useMemo(() => {
    const d = new Date(Date.now() + 7 * 24 * 3600 * 1000)
    d.setHours(18, 0, 0, 0)
    return toLocalInput(d.toISOString())
  }, [])

  const [form, setForm] = useState({
    title: '',
    description: '',
    groupId: groups[0]?.id ?? '',
    dueDate: inAWeek,
    problemIds: [],
  })
  const [loading, setLoading] = useState(!isNew)
  const [errors, setErrors] = useState({})
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)
  const [filter, setFilter] = useState('')

  useEffect(() => {
    if (isNew) return
    api(`/homework/${homeworkId}`)
      .then((h) =>
        setForm({
          title: h.title,
          description: h.description || '',
          groupId: h.groupId,
          dueDate: toLocalInput(h.dueDate),
          problemIds: h.problems.map((p) => p.id),
        }),
      )
      .catch((err) => setMessage(err.message))
      .finally(() => setLoading(false))
  }, [homeworkId, isNew])

  const set = (key) => (e) => setForm({ ...form, [key]: e.target.value })

  function toggleProblem(id) {
    const has = form.problemIds.includes(id)
    setForm({ ...form, problemIds: has ? form.problemIds.filter((x) => x !== id) : [...form.problemIds, id] })
  }

  const visibleProblems = problems.filter((p) => {
    const term = filter.trim().toLowerCase()
    if (!term) return true
    return p.title.toLowerCase().includes(term) || p.tags.some((t) => t.name.includes(term))
  })

  async function submit(e) {
    e.preventDefault()
    setBusy(true)
    setErrors({})
    setMessage('')
    const body = {
      title: form.title,
      description: form.description,
      groupId: Number(form.groupId),
      dueDate: form.dueDate ? new Date(form.dueDate).toISOString() : '',
      problemIds: form.problemIds,
    }
    try {
      if (isNew) await api('/homework', { method: 'POST', body })
      else await api(`/homework/${homeworkId}`, { method: 'PUT', body })
      notify(isNew ? 'Homework assigned.' : 'Homework updated.')
      onSaved()
    } catch (err) {
      if (err instanceof ApiError && err.details.length) setErrors(err.fieldErrors())
      else setMessage(err.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={isNew ? 'New homework' : 'Edit homework'} onClose={onClose} wide>
      {loading ? (
        <Spinner />
      ) : (
        <form onSubmit={submit} noValidate className="form">
          {message && <div className="alert alert-error">{message}</div>}
          <div className="form-grid">
            <Field label="Title" error={errors.title}>
              <input value={form.title} onChange={set('title')} placeholder="Week 4: Graphs" />
            </Field>
            <Field label="Group" error={errors.groupId}>
              <select value={form.groupId} onChange={set('groupId')}>
                {groups.map((g) => (
                  <option key={g.id} value={g.id}>
                    {g.name}
                  </option>
                ))}
              </select>
            </Field>
            <Field label="Due date" error={errors.dueDate}>
              <input type="datetime-local" value={form.dueDate} onChange={set('dueDate')} />
            </Field>
          </div>
          <Field label="Description (optional)" error={errors.description}>
            <textarea rows={2} value={form.description} onChange={set('description')} />
          </Field>

          <Field
            label={`Problems (${form.problemIds.length} selected)`}
            error={errors.problemIds}
            hint="Pick the problems students must solve."
          >
            <input placeholder="Filter by title or tag…" value={filter} onChange={(e) => setFilter(e.target.value)} />
          </Field>
          <div className="pick-list">
            {visibleProblems.map((p) => (
              <label key={p.id} className={`pick ${form.problemIds.includes(p.id) ? 'pick-on' : ''}`}>
                <input type="checkbox" checked={form.problemIds.includes(p.id)} onChange={() => toggleProblem(p.id)} />
                <span className="pick-title">{p.title}</span>
                <span className="tags">
                  {p.tags.map((t) => (
                    <Tag key={t.id} name={t.name} />
                  ))}
                </span>
              </label>
            ))}
            {visibleProblems.length === 0 && <div className="muted small">No problems match.</div>}
          </div>

          <div className="modal-actions">
            <button type="button" className="btn btn-ghost" onClick={onClose}>
              Cancel
            </button>
            <button className="btn btn-primary" disabled={busy}>
              {busy ? 'Saving…' : isNew ? 'Assign homework' : 'Save changes'}
            </button>
          </div>
        </form>
      )}
    </Modal>
  )
}
