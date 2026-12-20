import React, { useEffect, useState } from 'react'
import { createRoot } from 'react-dom/client'
import './style.css'

async function api(path, method = 'GET', body) {
  const res = await fetch('/api' + path, { method, headers: body ? { 'Content-Type': 'application/json' } : undefined, body: body ? JSON.stringify(body) : undefined })
  const data = await res.json().catch(() => null)
  if (!res.ok) throw new Error(data?.message || (res.status === 401 ? 'Необходим вход' : 'Ошибка запроса'))
  return data
}
const dateText = value => new Date(value).toLocaleString('ru-RU', { dateStyle: 'medium', timeStyle: 'short' })
const seatText = (n, cols) => `ряд ${Math.ceil(n / cols)}, место ${(n - 1) % cols + 1}`
const emptyMovie = { title: '', genre: '', description: '', venue: '', duration: 90, age: 12 }
const emptySession = { startsAt: '', price: 350, rows: 8, columns: 10 }
function params(filters) {
  return new URLSearchParams(Object.entries(filters).filter(([, value]) => value !== '')).toString()
}
function App() {
  const [page, setPage] = useState('catalog')
  const [movie, setMovie] = useState(null)
  const [session, setSession] = useState(null)
  const [confirmation, setConfirmation] = useState(null)
  const [error, setError] = useState('')
  async function open(id) {
    try { setMovie(await api('/events/' + id)); setSession(null); setPage('movie'); setError('') }
    catch (e) { setError(e.message) }
  }
  return <>
    <header><div className="shell nav"><button className="brand" onClick={() => setPage('catalog')}>КиноЛев</button><nav><button onClick={() => setPage('catalog')}>Афиша</button><button onClick={() => setPage('admin')}>Администратор</button></nav></div></header>
    <div className="battle-layout">
      <div className="battle-side battle-left" aria-hidden="true"><img src="/hero-chainsaw.png" alt=""/></div>
      <main className="shell">
      {error && <p className="error">{error}</p>}
      {page === 'catalog' && <Catalog open={open}/>}
      {page === 'movie' && movie && <><button className="back" onClick={() => setPage('catalog')}>← Афиша</button><div className="movie-head"><div className="poster large">{movie.poster ? <img src={movie.poster} alt={movie.title}/> : movie.title}</div><div><h1>{movie.title}</h1><p className="muted">{movie.genre} · {movie.duration} мин. · {movie.age}+</p><p>{movie.description}</p><p>{movie.venue}</p><h2>Сеансы</h2><div className="sessions">{movie.sessions.filter(s => new Date(s.startsAt) > new Date()).map(s => <button key={s.id} className={session?.id === s.id ? 'selected' : ''} onClick={() => setSession(s)}>{dateText(s.startsAt)}<small>{s.price} ₽</small></button>)}</div>{!movie.sessions.some(s => new Date(s.startsAt) > new Date()) && <p>Нет доступных сеансов.</p>}</div></div>{session && <Booking key={session.id} session={session} onSuccess={result => { setConfirmation(result); setPage('confirmation') }}/>}</>}
      {page === 'confirmation' && confirmation && <section className="panel confirmation"><h1>Бронирование подтверждено</h1><p>{movie.title} · {dateText(session.startsAt)}</p><p>{movie.venue}</p><p>{confirmation.seats.map(n => seatText(n, session.columns)).join('; ')}</p><p>Код брони</p><strong className="code">{confirmation.code}</strong><p>Сумма: {confirmation.total} ₽</p><button className="primary" onClick={() => setPage('catalog')}>Вернуться к афише</button></section>}
      {page === 'admin' && <Admin/>}
      </main>
      <div className="battle-side battle-right" aria-hidden="true"><img src="/attacking-shark.png" alt=""/></div>
    </div>
  </>
}
function Catalog({ open }) {
  const [filters, setFilters] = useState({ genre: '', age: '', date: '' })
  const [movies, setMovies] = useState([])
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)
  const [genres, setGenres] = useState([])
  useEffect(() => { api('/events').then(m => setGenres([...new Set(m.map(x => x.genre))])).catch(e => setError(e.message)) }, [])
  useEffect(() => {
    let active = true
    setLoading(true)
    api('/events?' + params(filters)).then(m => { if (active) { setMovies(m); setError('') } }).catch(e => { if (active) setError(e.message) }).finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [filters])
  const change = e => setFilters({ ...filters, [e.target.name]: e.target.value })
  return <><h1>Афиша</h1><div className="filters"><label>Дата<input type="date" name="date" value={filters.date} onChange={change}/></label><label>Жанр<select name="genre" value={filters.genre} onChange={change}><option value="">Все жанры</option>{genres.map(g => <option key={g}>{g}</option>)}</select></label><label>Возраст<select name="age" value={filters.age} onChange={change}><option value="">Любой</option>{[0,6,12,16,18].map(a => <option key={a} value={a}>{a}+</option>)}</select></label><button onClick={() => setFilters({ genre: '', age: '', date: '' })}>Сбросить</button></div>{error && <p className="error">{error}</p>}{loading ? <p>Загрузка...</p> : movies.length === 0 ? <p>Мероприятия не найдены.</p> : <div className="catalog">{movies.map(m => <article key={m.id} className="card"><button className="poster" onClick={() => open(m.id)}>{m.poster ? <img src={m.poster} alt={m.title}/> : m.title}</button><div className="card-body"><h2><button className="text-button" onClick={() => open(m.id)}>{m.title}</button></h2><p className="muted">{m.genre} · {m.age}+ · {m.duration} мин.</p><p>{m.venue}</p><button className="primary" onClick={() => open(m.id)}>Выбрать сеанс</button></div></article>)}</div>}</>
}
function Booking({ session, onSuccess }) {
  const [hall, setHall] = useState(null)
  const [selected, setSelected] = useState([])
  const [contact, setContact] = useState({ name: '', email: '', phone: '' })
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const refresh = async () => {
    const data = await api('/sessions/' + session.id + '/seats')
    setHall(data); setSelected(old => old.filter(n => !data.occupied.includes(n)))
  }
  useEffect(() => { refresh().catch(e => setError(e.message)) }, [session.id])
  function toggle(n) {
    setError('')
    if (selected.includes(n)) setSelected(selected.filter(x => x !== n))
    else if (selected.length < 5) setSelected([...selected, n])
    else setError('Можно выбрать не более 5 мест.')
  }
  async function submit(e) {
    e.preventDefault(); setBusy(true); setError('')
    try { onSuccess(await api('/bookings', 'POST', { screeningId: session.id, seats: selected, ...contact })) }
    catch (e) { setError(e.message); await refresh().catch(() => {}) }
    finally { setBusy(false) }
  }
  return <section className="booking panel"><h2>Выбор мест</h2><p className="muted">{dateText(session.startsAt)} · до 5 мест</p>{error && <p className="error">{error}</p>}{hall && <><div className="hall-scroll"><div className="hall" style={{ minWidth: hall.columns * 36 + 45 }}><div className="screen">ЭКРАН</div>{Array.from({ length: hall.rows }, (_, row) => <div className="seat-row" key={row}><span>{row + 1}</span>{Array.from({ length: hall.columns }, (_, col) => { const n = row * hall.columns + col + 1; return <button key={n} disabled={hall.occupied.includes(n)} aria-label={seatText(n, hall.columns)} aria-pressed={selected.includes(n)} className={'seat ' + (selected.includes(n) ? 'chosen' : '')} onClick={() => toggle(n)}>{col + 1}</button> })}</div>)}</div></div><div className="legend"><span>□ Свободно</span><span className="taken-label">■ Занято</span><span className="chosen-label">■ Выбрано</span></div><form className="booking-form" onSubmit={submit}><p>{selected.length ? selected.map(n => seatText(n, hall.columns)).join('; ') : 'Выберите места на схеме'}</p><div className="form-grid">{[['name','Имя','text'],['email','Email','email'],['phone','Телефон','tel']].map(([key,label,type]) => <label key={key}>{label}<input required type={type} value={contact[key]} onChange={e => setContact({ ...contact, [key]: e.target.value })}/></label>)}</div><div className="total"><strong>Итого: {selected.length * hall.price} ₽</strong><button className="primary" disabled={!selected.length || busy}>Забронировать</button></div></form></>}</section>
}
function Admin() {
  const [logged, setLogged] = useState(false)
  const [credentials, setCredentials] = useState({ username: '', password: '' })
  const [tab, setTab] = useState('events')
  const [movies, setMovies] = useState([])
  const [bookings, setBookings] = useState([])
  const [filters, setFilters] = useState({ movieId: '', sessionId: '', date: '' })
  const [edit, setEdit] = useState(null)
  const [sessionEdit, setSessionEdit] = useState(null)
  const [error, setError] = useState('')
  const load = () => api('/events').then(setMovies)
  const loadBookings = () => api('/admin/bookings?' + params(filters)).then(setBookings)
  useEffect(() => { api('/admin/me').then(() => setLogged(true)).catch(() => {}) }, [])
  useEffect(() => { if (logged) load().catch(e => setError(e.message)) }, [logged])
  useEffect(() => { if (logged && tab === 'bookings') loadBookings().catch(e => setError(e.message)) }, [logged, tab, filters])
  async function handle(action) { setError(''); try { await action() } catch (e) { setError(e.message) } }
  async function login(e) { e.preventDefault(); await handle(async () => { await api('/admin/login', 'POST', credentials); setLogged(true) }) }
  if (!logged) return <section className="panel login"><h1>Вход администратора</h1>{error && <p className="error">{error}</p>}<form onSubmit={login}><label>Логин<input required value={credentials.username} onChange={e => setCredentials({ ...credentials, username: e.target.value })}/></label><label>Пароль<input required type="password" value={credentials.password} onChange={e => setCredentials({ ...credentials, password: e.target.value })}/></label><button className="primary">Войти</button></form></section>
  return <><div className="title-row"><h1>Управление кинотеатром</h1><button onClick={() => handle(async () => { await api('/admin/logout','POST'); setLogged(false) })}>Выйти</button></div><div className="tabs"><button className={tab === 'events' ? 'selected' : ''} onClick={() => setTab('events')}>Мероприятия</button><button className={tab === 'bookings' ? 'selected' : ''} onClick={() => setTab('bookings')}>Бронирования</button></div>{error && <p className="error">{error}</p>}
  {tab === 'events' ? <><button className="primary" onClick={() => setEdit({ ...emptyMovie })}>Добавить мероприятие</button>{edit && <form className="panel editor" onSubmit={e => { e.preventDefault(); handle(async () => { await api('/admin/events' + (edit.id ? '/' + edit.id : ''), edit.id ? 'PUT' : 'POST', { ...edit, duration: Number(edit.duration), age: Number(edit.age) }); setEdit(null); await load() }) }}><h2>{edit.id ? 'Редактирование' : 'Новое мероприятие'}</h2><div className="form-grid">{[['title','Название'],['genre','Жанр'],['venue','Площадка'],['duration','Длительность (мин.)']].map(([key,label]) => <label key={key}>{label}<input required type={key === 'duration' ? 'number' : 'text'} value={edit[key]} onChange={e => setEdit({ ...edit,[key]: e.target.value })}/></label>)}<label>Возраст<select value={edit.age} onChange={e => setEdit({ ...edit, age: e.target.value })}>{[0,6,12,16,18].map(a => <option key={a}>{a}</option>)}</select></label></div><label>Описание<textarea required value={edit.description} onChange={e => setEdit({ ...edit, description: e.target.value })}/></label><button className="primary">Сохранить</button> <button type="button" onClick={() => setEdit(null)}>Отмена</button></form>}
  {movies.map(m => <section key={m.id} className="panel admin-movie"><div className="title-row"><h2>{m.title}</h2><div className="actions"><button onClick={() => setEdit({ ...m })}>Изменить</button><button className="danger" onClick={() => confirm('Удалить мероприятие и его бронирования?') && handle(async () => { await api('/admin/events/' + m.id, 'DELETE'); await load() })}>Удалить</button></div></div><p className="muted">{m.genre} · {m.venue}</p>{m.sessions.map(s => <div className="session-row" key={s.id}><span>{dateText(s.startsAt)} · {s.price} ₽ · {s.rows} × {s.columns}</span><div className="actions"><button onClick={() => setSessionEdit({ ...s, startsAt: s.startsAt.slice(0,16), movieId: m.id })}>Изменить</button><button className="danger" onClick={() => confirm('Удалить сеанс и бронирования?') && handle(async () => { await api('/admin/sessions/' + s.id, 'DELETE'); await load() })}>Удалить</button></div></div>)}<button onClick={() => setSessionEdit({ ...emptySession, movieId: m.id })}>Добавить сеанс</button>{sessionEdit?.movieId === m.id && <form className="editor" onSubmit={e => { e.preventDefault(); handle(async () => { const s = sessionEdit; await api(s.id ? '/admin/sessions/' + s.id : '/admin/events/' + m.id + '/sessions', s.id ? 'PUT' : 'POST', { startsAt: s.startsAt, price: +s.price, rows: +s.rows, columns: +s.columns }); setSessionEdit(null); await load() }) }}><div className="form-grid">{[['startsAt','Дата и время','datetime-local'],['price','Цена','number'],['rows','Ряды','number'],['columns','Места в ряду','number']].map(([key,label,type]) => <label key={key}>{label}<input type={type} required value={sessionEdit[key]} onChange={e => setSessionEdit({ ...sessionEdit, [key]: e.target.value })}/></label>)}</div><button className="primary">Сохранить сеанс</button> <button type="button" onClick={() => setSessionEdit(null)}>Отмена</button></form>}</section>)}</> :
  <><div className="filters"><label>Мероприятие<select value={filters.movieId} onChange={e => setFilters({ ...filters, movieId: e.target.value, sessionId: '' })}><option value="">Все</option>{movies.map(m => <option key={m.id} value={m.id}>{m.title}</option>)}</select></label><label>Сеанс<select value={filters.sessionId} onChange={e => setFilters({ ...filters, sessionId: e.target.value })}><option value="">Все</option>{movies.filter(m => !filters.movieId || m.id === +filters.movieId).flatMap(m => m.sessions.map(s => <option key={s.id} value={s.id}>{m.title} — {dateText(s.startsAt)}</option>))}</select></label><label>Дата сеанса<input type="date" value={filters.date} onChange={e => setFilters({ ...filters, date: e.target.value })}/></label></div>{!bookings.length ? <p>Бронирований нет.</p> : bookings.map(b => <section className="panel admin-movie" key={b.id}><div className="title-row"><h2>{b.movie}</h2><button className="danger" onClick={() => confirm('Отменить бронирование?') && handle(async () => { await api('/admin/bookings/' + b.id, 'DELETE'); await loadBookings() })}>Отменить бронь</button></div><p>{dateText(b.startsAt)} · {b.total} ₽</p><p>{b.name} · {b.email} · {b.phone}</p><p>{b.seats.map(n => seatText(n,b.columns)).join('; ')}</p><p className="code">{b.code}</p><small>Создано: {dateText(b.createdAt)}</small></section>)}</>}
  </>
}
createRoot(document.getElementById('root')).render(<App/>)
