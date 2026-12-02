import { useEffect, useState } from 'react'
import { api, fmtDate } from '../api'
import { useMe } from '../App'

export default function Users() {
  const { me } = useMe()
  const [d, setD] = useState<any>(null); const [email, setEmail] = useState(''); const [role, setRole] = useState('User')
  const [msg, setMsg] = useState<{ ok: boolean; text: string; link?: string } | null>(null)
  const [pwFor, setPwFor] = useState<{ id: string; email: string } | null>(null); const [newPw, setNewPw] = useState('')
  const [act, setAct] = useState<any>(null); const [reqs, setReqs] = useState<any[]>([])
  const load = () => { api('/api/users').then(setD); api('/api/password-requests').then(setReqs).catch(() => {}) }
  useEffect(() => { load() }, [])
  const show = (r: any, verb: string) => setMsg(r.emailStatus === 'Failed'
    ? { ok: false, text: `Email failed: ${r.emailError}`, link: r.inviteLink }
    : { ok: true, text: `${verb} ${r.email}.`, link: r.inviteLink })
  const run = async (fn: () => Promise<any>) => { try { await fn() } catch (x: any) { setMsg({ ok: false, text: x.message }) } load() }

  if (!d) return <p className="muted">Loading…</p>
  return (
    <>
      <h1>Users</h1>
      <form className="row card" onSubmit={e => { e.preventDefault(); run(async () => { const r = await api('/api/invites', { method: 'POST', body: { email, role } }); show(r, 'Invite sent to'); setEmail('') }) }}>
        <input type="email" placeholder="Email to invite" value={email} onChange={e => setEmail(e.target.value)} required />
        <select value={role} onChange={e => setRole(e.target.value)}><option>User</option><option>SuperAdmin</option></select>
        <button className="primary">Invite</button>
      </form>
      {pwFor && (
        <div className="modal"><form className="card" onSubmit={e => { e.preventDefault(); run(async () => { await api(`/api/users/${pwFor.id}/password`, { method: 'POST', body: { password: newPw } }); setMsg({ ok: true, text: `Password changed for ${pwFor.email}. They are signed out everywhere. Tell them the new password.` }); setPwFor(null); setNewPw('') }) }}>
          <h2>Change password for {pwFor.email}</h2>
          <label>New password (at least 12 characters, not a common password)<input type="password" autoComplete="new-password" value={newPw} onChange={e => setNewPw(e.target.value)} autoFocus required /></label>
          <div className="row"><button type="button" onClick={() => { setPwFor(null); setNewPw('') }}>Cancel</button><button className="primary">Change password</button></div>
        </form></div>
      )}
      {msg && <div className={`banner ${msg.ok ? 'ok' : 'warn'}`}>{msg.text}
        {msg.link && <div>Link (shown once, copy it if the email doesn't arrive): <input readOnly value={msg.link} onFocus={e => e.target.select()} style={{ width: '60%' }} /> <button onClick={() => navigator.clipboard.writeText(msg.link!)}>Copy</button></div>}</div>}

      {reqs.length > 0 && <>
        <h2>Password reset requests</h2>
        <table><thead><tr><th>Email</th><th>Asked</th><th>Times</th><th></th></tr></thead><tbody>
          {reqs.map((r: any) => <tr key={r.id}><td>{r.email}</td><td>{fmtDate(r.requestedUtc)}</td><td>{r.count}</td>
            <td><button className="primary" onClick={() => run(async () => { const x = await api(`/api/users/${r.userId}/reset-password`, { method: 'POST' }); setMsg({ ok: x.ok, text: x.ok ? `Reset link sent to ${r.email}.` : `Email failed: ${x.error}`, link: x.resetLink }) })}>Send reset link</button>{' '}
              <button onClick={() => setPwFor({ id: r.userId, email: r.email })}>Change password</button>{' '}
              <button onClick={() => run(() => api(`/api/password-requests/${r.id}/dismiss`, { method: 'POST' }))}>Dismiss</button></td></tr>)}
        </tbody></table></>}

      {d.invites.length > 0 && <>
        <h2>Pending invites</h2>
        <table><thead><tr><th>Email</th><th>Role</th><th>Email status</th><th>Expires</th><th></th></tr></thead><tbody>
          {d.invites.map((i: any) => <tr key={i.id}><td>{i.email}</td><td>{i.role}</td>
            <td>{i.emailStatus === 'Failed' ? <span className="error">Email failed: {i.lastEmailError}</span> : i.emailStatus}</td>
            <td>{i.expired ? <span className="error">Expired</span> : fmtDate(i.expiresUtc)}</td>
            <td><button onClick={() => run(async () => show(await api(`/api/invites/${i.id}/resend`, { method: 'POST' }), 'Invite re-sent to'))}>Resend</button>{' '}
              <button onClick={() => run(() => api(`/api/invites/${i.id}/revoke`, { method: 'POST' }))}>Revoke</button></td></tr>)}
        </tbody></table></>}

      <h2>Users</h2>
      <table><thead><tr><th>Email</th><th>Role</th><th>Status</th><th>Two-step</th><th title="Email this administrator when someone needs attention (for example a password reset request)">Email alerts</th><th>Last login</th><th></th></tr></thead><tbody>
        {d.users.map((u: any) => <tr key={u.id}><td>{u.email}</td>
          <td><select value={u.role} disabled={u.id === me?.id} onChange={e => run(() => api(`/api/users/${u.id}`, { method: 'PATCH', body: { role: e.target.value } }))}><option>User</option><option>SuperAdmin</option></select></td>
          <td>{u.isActive ? 'Active' : 'Deactivated'}</td><td>{u.twoFactor ? 'Authenticator app' : 'Not set up yet'}</td>
          <td>{u.role === 'SuperAdmin'
            ? <input type="checkbox" style={{ width: 'auto', margin: 0 }} checked={u.notify !== false} title="Email this administrator when someone needs attention" onChange={e => run(() => api(`/api/users/${u.id}`, { method: 'PATCH', body: { notify: e.target.checked } }))} />
            : <span className="muted">–</span>}</td>
          <td>{fmtDate(u.lastLoginUtc)}</td>
          <td>{u.id !== me?.id && <button onClick={() => run(() => api(`/api/users/${u.id}`, { method: 'PATCH', body: { isActive: !u.isActive } }))}>{u.isActive ? 'Deactivate' : 'Reactivate'}</button>}{' '}
            <button onClick={() => setPwFor({ id: u.id, email: u.email })}>Change password</button>{' '}
            <button onClick={() => { if (confirm(`Reset two-step for ${u.email}? They will sign in with an emailed code and set up their authenticator app again.`)) run(async () => { await api(`/api/users/${u.id}/reset-two-factor`, { method: 'POST' }); setMsg({ ok: true, text: `Two-step reset for ${u.email}.` }) }) }}>Reset two-step</button>{' '}
            <button onClick={() => run(async () => { const r = await api(`/api/users/${u.id}/reset-password`, { method: 'POST' }); setMsg({ ok: r.ok, text: r.ok ? `Reset link sent to ${u.email}.` : `Email failed: ${r.error}`, link: r.resetLink }) })}>Send reset link</button>
            {u.id !== me?.id && <>{' '}<button onClick={() => { if (confirm(`Remove ${u.email}? They will no longer be able to sign in. Their upload history is kept.`)) run(async () => { await api(`/api/users/${u.id}`, { method: 'DELETE' }); setMsg({ ok: true, text: `${u.email} was removed.` }) }) }}>Remove</button></>}</td></tr>)}
      </tbody></table>

      <h2>Recent activity</h2>
      {!act ? <button onClick={() => api('/api/audit').then(setAct).catch((x: any) => setMsg({ ok: false, text: x.message }))}>Show sign-ins and downloads</button> : <>
        <button onClick={() => setAct(null)}>Hide</button>
        <h3>Downloads (latest 100)</h3>
        <table><thead><tr><th>When</th><th>Who</th><th>Plan / folder</th><th>File</th></tr></thead><tbody>
          {act.downloads.map((d: any, i: number) => <tr key={i}><td>{fmtDate(d.atUtc)}</td><td>{d.who}</td><td>{d.plan} / {d.folder}</td><td>{d.file}</td></tr>)}
          {act.downloads.length === 0 && <tr><td colSpan={4} className="muted">No downloads yet.</td></tr>}
        </tbody></table>
        <h3>Sign-ins (latest 100)</h3>
        <table><thead><tr><th>When</th><th>Who</th><th>What</th><th>From</th></tr></thead><tbody>
          {act.logins.map((l: any, i: number) => <tr key={i}><td>{fmtDate(l.atUtc)}</td><td>{l.who ?? 'unknown'}</td><td className={l.kind.endsWith('failed') ? 'error' : ''}>{l.kind.replace('_', ' ')}</td><td>{l.ip}</td></tr>)}
        </tbody></table>
      </>}
    </>
  )
}
