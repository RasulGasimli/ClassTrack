import { useCallback, useEffect, useState } from 'react'
import { api, notify } from '../api'
import { EmptyState, ErrorBox, PageHeader, Spinner } from '../components/ui'

// FR-02: groups and the students in them.
export default function TeacherGroups() {
  const [groups, setGroups] = useState(null)
  const [students, setStudents] = useState([])
  const [selectedId, setSelectedId] = useState(null)
  const [detail, setDetail] = useState(null)
  const [newName, setNewName] = useState('')
  const [addId, setAddId] = useState('')
  const [error, setError] = useState(null)

  const loadGroups = useCallback(async () => {
    setError(null)
    try {
      const [g, s] = await Promise.all([api('/groups'), api('/students')])
      setGroups(g)
      setStudents(s)
      setSelectedId((current) => current ?? g[0]?.id ?? null)
    } catch (err) {
      setError(err)
    }
  }, [])

  const loadDetail = useCallback(async () => {
    if (!selectedId) {
      setDetail(null)
      return
    }
    try {
      setDetail(await api(`/groups/${selectedId}`))
    } catch (err) {
      notify(err.message, 'error')
    }
  }, [selectedId])

  useEffect(() => {
    loadGroups()
  }, [loadGroups])

  useEffect(() => {
    loadDetail()
  }, [loadDetail])

  async function createGroup(e) {
    e.preventDefault()
    try {
      const g = await api('/groups', { method: 'POST', body: { name: newName } })
      setNewName('')
      notify('Group created.')
      setSelectedId(g.id)
      loadGroups()
    } catch (err) {
      notify(err.details?.[0]?.message || err.message, 'error')
    }
  }

  async function rename() {
    const name = window.prompt('New group name', detail.name)
    if (!name || name === detail.name) return
    try {
      await api(`/groups/${detail.id}`, { method: 'PUT', body: { name } })
      notify('Group renamed.')
      loadGroups()
      loadDetail()
    } catch (err) {
      notify(err.details?.[0]?.message || err.message, 'error')
    }
  }

  async function removeGroup() {
    if (!window.confirm(`Delete "${detail.name}" with all its homework?`)) return
    try {
      await api(`/groups/${detail.id}`, { method: 'DELETE' })
      notify('Group deleted.')
      setSelectedId(null)
      loadGroups()
    } catch (err) {
      notify(err.message, 'error')
    }
  }

  async function addStudent() {
    if (!addId) return
    try {
      await api(`/groups/${detail.id}/students`, { method: 'POST', body: { studentId: Number(addId) } })
      setAddId('')
      notify('Student added.')
      loadDetail()
      loadGroups()
    } catch (err) {
      notify(err.details?.[0]?.message || err.message, 'error')
    }
  }

  async function removeStudent(student) {
    try {
      await api(`/groups/${detail.id}/students/${student.id}`, { method: 'DELETE' })
      notify(`${student.fullName} removed.`)
      loadDetail()
      loadGroups()
    } catch (err) {
      notify(err.message, 'error')
    }
  }

  const memberIds = new Set(detail?.students.map((s) => s.id) ?? [])
  const addable = students.filter((s) => !memberIds.has(s.id))

  return (
    <>
      <PageHeader title="Groups" subtitle="Organize students into groups to assign homework." />
      <ErrorBox error={error} onRetry={loadGroups} />
      {!groups && !error && <Spinner />}

      {groups && (
        <div className="split">
          <div className="panel">
            <form className="inline-add" onSubmit={createGroup}>
              <input placeholder="New group name" value={newName} onChange={(e) => setNewName(e.target.value)} />
              <button className="btn btn-primary">Create</button>
            </form>
            <div className="list">
              {groups.map((g) => (
                <button
                  key={g.id}
                  className={`list-item ${g.id === selectedId ? 'list-active' : ''}`}
                  onClick={() => setSelectedId(g.id)}
                >
                  <span className="strong">{g.name}</span>
                  <span className="muted small">
                    {g.studentCount} students · {g.homeworkCount} homework
                  </span>
                </button>
              ))}
              {groups.length === 0 && <EmptyState title="No groups yet">Create one above.</EmptyState>}
            </div>
          </div>

          <div className="panel">
            {!detail && <EmptyState title="Select a group" />}
            {detail && (
              <>
                <div className="panel-head">
                  <h2>{detail.name}</h2>
                  <div className="row-actions">
                    <button className="btn btn-small btn-ghost" onClick={rename}>
                      Rename
                    </button>
                    <button className="btn btn-small btn-danger-ghost" onClick={removeGroup}>
                      Delete
                    </button>
                  </div>
                </div>

                <div className="inline-add">
                  <select value={addId} onChange={(e) => setAddId(e.target.value)}>
                    <option value="">Add a student…</option>
                    {addable.map((s) => (
                      <option key={s.id} value={s.id}>
                        {s.fullName} ({s.email})
                      </option>
                    ))}
                  </select>
                  <button className="btn btn-primary" onClick={addStudent} disabled={!addId}>
                    Add
                  </button>
                </div>

                {detail.students.length === 0 ? (
                  <EmptyState title="No students in this group yet" />
                ) : (
                  <ul className="members">
                    {detail.students.map((s) => (
                      <li key={s.id}>
                        <span className="avatar avatar-small">
                          {s.fullName
                            .split(' ')
                            .map((p) => p[0])
                            .join('')
                            .slice(0, 2)}
                        </span>
                        <div className="member-meta">
                          <div className="strong">{s.fullName}</div>
                          <div className="muted small">{s.email}</div>
                        </div>
                        <button className="btn btn-small btn-danger-ghost" onClick={() => removeStudent(s)}>
                          Remove
                        </button>
                      </li>
                    ))}
                  </ul>
                )}
              </>
            )}
          </div>
        </div>
      )}
    </>
  )
}
