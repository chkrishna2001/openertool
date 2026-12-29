// A small local API for the Rest examples in the Opener docs.
// Run:  node demo-api.mjs      (listens on http://127.0.0.1:8765 only)
import http from 'node:http';

http
  .createServer((req, res) => {
    let body = '';
    req.on('data', (chunk) => (body += chunk));
    req.on('end', () => {
      const send = (status, data) => {
        res.writeHead(status, { 'Content-Type': 'application/json' });
        res.end(JSON.stringify(data));
      };
      const path = new URL(req.url, 'http://localhost').pathname;
      const authorized = req.headers.authorization === 'Bearer tok-123';
      let json = null;
      if (body) {
        try {
          json = JSON.parse(body);
        } catch {
          return send(400, { error: 'body is not valid JSON' });
        }
      }

      if (path === '/login') {
        return json?.password === 'demo-password' || json?.password === 's3cr3t"pw'
          ? send(200, { data: { token: 'tok-123' } })
          : send(401, { error: 'bad credentials' });
      }
      if (path === '/me') {
        return authorized ? send(200, { name: 'Sam', projects: [{ id: 'p-7' }] }) : send(401, { error: 'unauthorized' });
      }
      if (path.startsWith('/projects/')) return send(200, { id: path.slice(10), open: 3 });
      if (path.startsWith('/users/')) return send(200, { login: decodeURIComponent(path.slice(7)), id: 42 });
      if (path.endsWith('/users')) {
        return send(201, { path, received: json, requestId: req.headers['x-request-id'] });
      }
      return send(404, { error: 'not found' });
    });
  })
  .listen(8765, '127.0.0.1', () => console.log('demo API on http://127.0.0.1:8765'));
