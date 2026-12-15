import { useEffect, useState } from 'react'
import TeacherHomework from './TeacherHomework'
import TeacherProblems from './TeacherProblems'
import TeacherGroups from './TeacherGroups'
import TeacherProgress from './TeacherProgress'
import TeacherMonitoring from './TeacherMonitoring'
import StudentHomework from './StudentHomework'
import StudentProgress from './StudentProgress'

const TEACHER_PAGES = [
  { id: 'homework', label: 'Homework', component: TeacherHomework },
  { id: 'problems', label: 'Problems', component: TeacherProblems },
  { id: 'groups', label: 'Groups', component: TeacherGroups },
  { id: 'progress', label: 'Progress', component: TeacherProgress },
  { id: 'monitoring', label: 'Monitoring', component: TeacherMonitoring },
]

const STUDENT_PAGES = [
  { id: 'homework', label: 'My homework', component: StudentHomework },
  { id: 'progress', label: 'My progress', component: StudentProgress },
]

// The signed-in layout: navigation on the left (top on phones), page on the right.
export default function Shell({ user, onSignOut }) {
  const pages = user.role === 'Teacher' ? TEACHER_PAGES : STUDENT_PAGES
  const [pageId, setPageId] = useState(pages[0].id)
  const [toast, setToast] = useState(null)
  const Page = (pages.find((p) => p.id === pageId) || pages[0]).component

  useEffect(() => {
    let timer
    const onToast = (e) => {
      setToast(e.detail)
      clearTimeout(timer)
      timer = setTimeout(() => setToast(null), 3500)
    }
    window.addEventListener('classtrack:toast', onToast)
    return () => {
      clearTimeout(timer)
      window.removeEventListener('classtrack:toast', onToast)
    }
  }, [])

  const initials = user.fullName
    .split(' ')
    .map((p) => p[0])
    .join('')
    .slice(0, 2)

  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand">
          <span className="brand-mark">CT</span>
          <span>ClassTrack</span>
        </div>
        <nav className="nav">
          {pages.map((p) => (
            <button
              key={p.id}
              className={`nav-item ${p.id === pageId ? 'nav-active' : ''}`}
              onClick={() => setPageId(p.id)}
            >
              {p.label}
            </button>
          ))}
        </nav>
        <div className="user-box">
          <span className="avatar">{initials}</span>
          <div className="user-meta">
            <div className="user-name">{user.fullName}</div>
            <div className="user-role">{user.role}</div>
          </div>
          <button className="btn btn-small btn-ghost" onClick={onSignOut}>
            Sign out
          </button>
        </div>
      </aside>

      <main className="content">
        <Page key={pageId} user={user} />
      </main>

      {toast && <div className={`toast toast-${toast.kind}`}>{toast.message}</div>}
    </div>
  )
}
