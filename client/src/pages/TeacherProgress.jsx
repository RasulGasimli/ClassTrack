import { useCallback, useEffect, useState } from 'react'
import { api, formatDate } from '../api'
import { EmptyState, ErrorBox, PageHeader, ProgressBar, Spinner, StatTile } from '../components/ui'

// UC-5 / FR-07: completion by student and by homework for one group.
export default function TeacherProgress() {
  const [groups, setGroups] = useState(null)
  const [groupId, setGroupId] = useState('')
  const [data, setData] = useState(null)
  const [error, setError] = useState(null)

  useEffect(() => {
    api('/groups')
      .then((g) => {
        setGroups(g)
        if (g.length) setGroupId(String(g[0].id))
      })
      .catch(setError)
  }, [])

  const load = useCallback(async () => {
    if (!groupId) return
    setError(null)
    setData(null)
    try {
      setData(await api(`/progress/groups/${groupId}`))
    } catch (err) {
      setError(err)
    }
  }, [groupId])

  useEffect(() => {
    load()
  }, [load])

  const behind = data ? data.students.filter((s) => s.percent < 50).length : 0

  return (
    <>
      <PageHeader title="Progress" subtitle="See how each group is doing and who needs help.">
        {groups && groups.length > 0 && (
          <select value={groupId} onChange={(e) => setGroupId(e.target.value)}>
            {groups.map((g) => (
              <option key={g.id} value={g.id}>
                {g.name}
              </option>
            ))}
          </select>
        )}
      </PageHeader>

      <ErrorBox error={error} onRetry={load} />
      {groups && groups.length === 0 && <EmptyState title="No groups yet">Create a group first.</EmptyState>}
      {groupId && !data && !error && <Spinner />}

      {data && (
        <>
          <div className="stats">
            <StatTile label="Overall completion" value={`${data.overallPercent}%`} sub="of all assigned problems" />
            <StatTile label="Students" value={data.studentCount} />
            <StatTile label="Homework" value={data.homeworks.length} />
            <StatTile label="Below 50%" value={behind} sub={behind ? 'may need help' : 'everyone on track'} />
          </div>

          <div className="split split-even">
            <section className="panel">
              <h2 className="panel-title">By student</h2>
              {data.students.length === 0 ? (
                <EmptyState title="No students in this group" />
              ) : (
                <table className="table table-plain">
                  <tbody>
                    {data.students.map((s) => (
                      <tr key={s.studentId}>
                        <td className="strong">{s.fullName}</td>
                        <td className="bar-cell">
                          <ProgressBar percent={s.percent} />
                        </td>
                        <td className="num">
                          {s.completed}/{s.assigned}
                        </td>
                        <td className="num strong">{s.percent}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </section>

            <section className="panel">
              <h2 className="panel-title">By homework</h2>
              {data.homeworks.length === 0 ? (
                <EmptyState title="No homework yet" />
              ) : (
                <table className="table table-plain">
                  <tbody>
                    {data.homeworks.map((h) => (
                      <tr key={h.homeworkId}>
                        <td>
                          <div className="strong">{h.title}</div>
                          <div className="muted small">Due {formatDate(h.dueDateUtc)}</div>
                        </td>
                        <td className="bar-cell">
                          <ProgressBar percent={h.percent} />
                        </td>
                        <td className="num strong">{h.percent}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </section>
          </div>
        </>
      )}
    </>
  )
}
