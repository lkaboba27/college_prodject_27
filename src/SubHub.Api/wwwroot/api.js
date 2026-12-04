function readSession() {
  try {
    const session = JSON.parse(sessionStorage.getItem('subhub.session') || 'null');
    return session?.user?.role === 'user' && typeof session.token === 'string' ? session : {};
  } catch { return {}; }
}

const session = readSession();
const API = {
  base: '/api',
  token: session.token,
  user: session.user,

  setAuth(resp) {
    if (resp.role !== 'user') throw new Error('Учётная запись администратора. Используйте приложение SubHub Admin');
    this.token = resp.token; this.user = { userId: resp.userId, fullName: resp.fullName, role: resp.role };
    sessionStorage.setItem('subhub.session', JSON.stringify({ token: this.token, user: this.user }));
  },
  logout() { this.token = null; this.user = null; sessionStorage.removeItem('subhub.session'); },

  async call(method, path, body) {
    const headers = body === undefined ? {} : { 'Content-Type': 'application/json' };
    const publicRequest = /^\/(?:auth\/|categories$|services(?:$|[/?]))/.test(path);
    const token = this.token;
    if (token && !publicRequest) headers.Authorization = 'Bearer ' + token;
    const res = await fetch(this.base + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
    if (res.status === 401 && !publicRequest && token === this.token) {
      this.logout(); location.hash = '#/login'; throw new Error('Нужно войти');
    }
    if (res.status === 204) return null;
    const data = await res.json().catch(() => ({}));
    if (!res.ok) throw new Error(data.message || Object.values(data.errors || {}).flat()[0] || 'Ошибка ' + res.status);
    return data;
  },
  get: (p) => API.call('GET', p),
  post: (p, b) => API.call('POST', p, b),
  patch: (p, b) => API.call('PATCH', p, b),

  // доменные методы
  categories: () => API.get('/categories'),
  services: (q = {}) => API.get('/services?' + new URLSearchParams(Object.fromEntries(Object.entries(q).filter(([,v]) => v)))),
  service: (id) => API.get('/services/' + id),
  register: (b) => API.post('/auth/register', b),
  login: (b) => API.post('/auth/login', b),
  mySubs: () => API.get('/subscriptions/my'),
  subscribe: (b) => API.post('/subscriptions', b),
  cancel: (id) => API.patch(`/subscriptions/${id}/cancel`),
  autoRenew: (id, on) => API.patch(`/subscriptions/${id}/auto-renew`, on),
  renew: (id, payment) => API.post(`/subscriptions/${id}/renew`, payment),
  myPayments: (year) => API.get('/payments/my' + (year ? '?year=' + year : '')),
  notifications: () => API.get('/notifications/my'),
  readAll: () => API.patch('/notifications/read-all'),
};
