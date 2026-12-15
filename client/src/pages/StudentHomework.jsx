import { useCallback, useEffect, useState } from 'react'
import { api, formatDate, notify, relativeTime } from '../api'
import { EmptyState, ErrorBox, PageHeader, ProgressBar, Spinner, Tag } from '../components/ui'

// UC-4: students see their homework and tick problems they completed.
export default function StudentHomework() {
  const [homework, setHomework] = useState(null)
  const [error, setError] = useState(null)
  const [saving, setSaving] = useState(null)

  const load = useCallback(async () => {
    setError(null)
    try {
      setHomework(await api('/homework'))
    } catch (err) {
      setError(err)
    }
  }, [])

  useEffect(() => {
    load()
  }, [load])

  async function toggle(hw, problem) {
    const key = `${hw.id}-${problem.id}`
    setSaving(key)
    const completed = !problem.completed
    try {
      await api(`/homework/${hw.id}/problems/${problem.id}/complete`, { method: completed ? 'POST' : 'DELETE' })
      // Update this homework locally so the page does not jump.
      setHomework((list) =>
        list.map((h) => {
          if (h.id !== hw.id) return h
          const problems = h.problems.map((p) => (p.id === problem.id ? { ...p, completed } : p))
          const done = problems.filter((p) => p.completed).length
          return { ...h, problems, completed: done, percent: Math.round((1000 * done) / problems.length) / 10 }
        }),
      )
      if (completed) notify(`Nice! "${problem.title}" marked as completed.`)
    } catch (err) {
      notify(err.message, 'error')
    } finally {
      setSaving(null)
    }
  }

  const open = (homework || []).filter((h) => !h.isOverdue)
  const closed = (homework || []).filter((h) => h.isOverdue)

  return (
    <>
      <PageHeader title="My homework" subtitle="Tick each problem when you have solved it." />
      <ErrorBox error={error} onRetry={load} />
      {!homework && !error && <Spinner />}
      {homework && homework.length === 0 && (
        <EmptyState title="No homework yet">When your teacher assigns homework, it appears here.</EmptyState>
      )}

      {[
        ['Open', open],
        ['Past due', closed],
      ].map(
        ([label, list]) =>
          list.length > 0 && (
            <section key={label}>
              <h2 className="section-title">{label}</h2>
              <div className="stack">
                {list.map((h) => (
                  <article key={h.id} className="card card-wide">
                    <div className="card-top">
                      <span className="pill">{h.groupName}</span>
                      <span className={`due ${h.isOverdue ? 'due-past' : ''}`} title={formatDate(h.dueDate)}>
                        Due {relativeTime(h.dueDate)}
                      </span>
                    </div>
                    <h3 className="card-title">{h.title}</h3>
                    {h.description && <p className="muted">{h.description}</p>}
                    <div className="progress-row">
                      <ProgressBar percent={h.percent} />
                      <span className="progress-label">
                        {h.completed}/{h.total}
                      </span>
                    </div>
                    <ul className="checklist">
                      {h.problems.map((p) => (
                        <li key={p.id} className={p.completed ? 'done' : ''}>
                          <label>
                            <input
                              type="checkbox"
                              checked={p.completed}
                              disabled={saving === `${h.id}-${p.id}`}
                              onChange={() => toggle(h, p)}
                            />
                            <span className="check-body">
                              <span className="strong">{p.title}</span>
                              <span className="muted small">{p.description}</span>
                              <span className="tags">
                                {p.tags.map((t) => (
                                  <Tag key={t} name={t} />
                                ))}
                              </span>
                            </span>
                          </label>
                        </li>
                      ))}
                    </ul>
                  </article>
                ))}
              </div>
            </section>
          ),
      )}
    </>
  )
}
