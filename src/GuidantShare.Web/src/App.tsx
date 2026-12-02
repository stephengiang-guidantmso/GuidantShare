import { createContext, lazy, Suspense, useContext, useEffect, useState } from 'react'
import { Link, Navigate, NavLink, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { api } from './api'
import { AcceptInvite, Forgot, Login, Reset } from './pages/AuthPages'
import Home from './pages/Home'
import Plan from './pages/Plan'
import Files from './pages/Files'
import Users from './pages/Users'
import Settings from './pages/Settings'

// The FileSync screens are only for SuperAdmins, so normal users never download them
const FileSyncPage = lazy(() => import('./filesync/FileSyncPage'))

export type Me = { id: string; email: string; role: string; twoFactor?: boolean; twoFactorRequired?: boolean; notify?: boolean }
const Ctx = createContext<{ me: Me | null; setMe: (m: Me | null) => void }>({ me: null, setMe: () => {} })
export const useMe = () => useContext(Ctx)

function Shell({ children }: { children: React.ReactNode }) {
  const { me, setMe } = useMe()
  const nav = useNavigate()
  const [health, setHealth] = useState<any>(null)
  const [waiting, setWaiting] = useState(0)   // people waiting for a password reset
  const isAdmin = me?.role === 'SuperAdmin'
  const needsSetup = !!me?.twoFactorRequired && !me.twoFactor      // must set up the authenticator app first: no other pages
  const loc = useLocation()
  useEffect(() => {
    if (!isAdmin) return
    const load = () => fetch('/health').then(r => r.json()).then(setHealth).catch(() => {})
    load()
    api('/api/password-requests').then((r: any[]) => setWaiting(r.length)).catch(() => {})
    window.addEventListener('sf-status-changed', load)
    return () => window.removeEventListener('sf-status-changed', load)
  }, [isAdmin, loc.pathname])
  return (
    <div className="container">
      <nav className="top-nav">
        <Link to="/" className="brand-left">
          <img src="/guidant-logo.png" alt="Guidant MSO" />
          <div>
            <div className="brand-title">GuidantShare</div>
            <div className="brand-subtitle">Guidant MSO Health Plan File Exchange</div>
          </div>
        </Link>
        <div className="nav-actions">
          {!needsSetup && <NavLink to="/" end className="nav-btn">Health Plans</NavLink>}
          {isAdmin && !needsSetup && <NavLink to="/admin/filesync" className="nav-btn">FileSync</NavLink>}
          {isAdmin && !needsSetup && <NavLink to="/admin/users" className="nav-btn">Users</NavLink>}
          <NavLink to="/settings" className="nav-btn">Settings</NavLink>
          <button className="nav-btn" onClick={async () => { await api('/api/auth/logout', { method: 'POST' }); setMe(null); nav('/login') }}>Log out</button>
        </div>
      </nav>
      {isAdmin && !needsSetup && waiting > 0 && (
        <div className="banner warn">{waiting === 1 ? '1 person is' : `${waiting} people are`} waiting for a password reset. <Link to="/admin/users">Open Users</Link></div>
      )}
      {isAdmin && !needsSetup && health?.sharefile !== 'connected' && (
        <div className="banner warn">ShareFile is not connected. <Link to="/settings">Connect ShareFile</Link> so the team can see and send files.</div>
      )}
      {isAdmin && health?.email === 'misconfigured' && <div className="banner warn">Invite email is misconfigured. Check the Graph settings.</div>}
      {isAdmin && health?.fileSync === 'unreachable' && <div className="banner warn">FileSync can't be reached. Health plans may be out of date and the FileSync screens won't load.</div>}
      <main>{children}</main>
    </div>
  )
}

export default function App() {
  const [me, setMe] = useState<Me | null>(null)
  const [loading, setLoading] = useState(true)
  useEffect(() => { api<Me>('/api/auth/me').then(setMe).catch(() => setMe(null)).finally(() => setLoading(false)) }, [])
  if (loading) return <div className="center muted">Loading…</div>

  // Until the authenticator app is set up, every page except Settings sends the person there
  const needsSetup = !!me && !!me.twoFactorRequired && !me.twoFactor
  const guard = (el: React.ReactNode, admin = false, allowDuringSetup = false) =>
    !me ? <Navigate to="/login" /> : needsSetup && !allowDuringSetup ? <Navigate to="/settings" /> : admin && me.role !== 'SuperAdmin' ? <Navigate to="/" /> : <Shell>{el}</Shell>

  return (
    <Ctx.Provider value={{ me, setMe }}>
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route path="/accept-invite" element={<AcceptInvite />} />
        <Route path="/forgot-password" element={<Forgot />} />
        <Route path="/reset-password" element={<Reset />} />
        <Route path="/" element={guard(<Home />)} />
        <Route path="/plans/:planKey" element={guard(<Plan />)} />
        <Route path="/plans/:planKey/:direction" element={guard(<Plan />)} />
        <Route path="/plans/:planKey/folders/:folderKey" element={guard(<Files />)} />
        <Route path="/admin/filesync" element={guard(<Suspense fallback={<p className="muted">Loading…</p>}><FileSyncPage /></Suspense>, true)} />
        <Route path="/admin/users" element={guard(<Users />, true)} />
        <Route path="/settings" element={guard(<Settings />, false, true)} />
        <Route path="/admin/settings" element={<Navigate to="/settings" replace />} />
        <Route path="*" element={<Navigate to="/" />} />
      </Routes>
    </Ctx.Provider>
  )
}
