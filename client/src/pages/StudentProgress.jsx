import { useEffect, useState } from 'react'
import { api, formatDate } from '../api'
import { EmptyState, ErrorBox, PageHeader, ProgressBar, Spinner, StatTile } from '../components/ui'

// FR-07: a student's own progress.
export default function StudentProgress() {
  const [data, setData] = useState(null)
  const [error, setError] = useState(null)

  useEffect(() => {
    api('/progress/me').then(setData).catch(setError)
  }, [])

  return (
    <>
      <PageHeader title="My progress" subtitle="Everything you have completed so far." />
      <ErrorBox error={error} />
      {!data && !error && <Spinner />}

      {data && (
        <>
          <div className="stats">
            <StatTile label="Overall" value={`${data.percent}%`} sub={`${data.completed} of ${data.total} problems`} />
            <StatTile label="Homework" value={data.homeworks.length} />
            <StatTile
              label="Fully completed"
              value={data.homeworks.filter((h) => h.total > 0 && h.completed === h.total).length}
            />
          </div>

          {data.homeworks.length === 0 ? (
            <EmptyState title="No homework yet" />
          ) : (
            <section className="panel">
              <table className="table table-plain">
                <tbody>
                  {data.homeworks.map((h) => (
                    <tr key={h.id}>
                      <td>
                        <div className="strong">{h.title}</div>
                        <div className="muted small">
                          {h.groupName} · due {formatDate(h.dueDate)}
                        </div>
                      </td>
                      <td className="bar-cell">
                        <ProgressBar percent={h.percent} />
                      </td>
                      <td className="num">
                        {h.completed}/{h.total}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          )}
        </>
      )}
    </>
  )
}
