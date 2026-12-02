import { BrowserRouter, Route, Routes } from 'react-router-dom';

function AdminLanding() {
  return (
    <main style={{ padding: '2rem', maxWidth: '960px', margin: '0 auto' }}>
      <header style={{ borderBottom: '1px solid var(--sf-border)', paddingBottom: '1rem' }}>
        <h1 style={{ color: 'var(--sf-brand-primary)', margin: 0 }}>ShipFlow Admin Portal</h1>
        <p style={{ color: 'var(--sf-text-muted)', marginTop: '0.5rem' }}>
          Multi-tenant logistics operations control tower (24 operational modules).
        </p>
      </header>
      <section
        style={{
          marginTop: '1.5rem',
          padding: '1.25rem',
          background: 'var(--sf-bg-surface)',
          border: '1px solid var(--sf-border)',
          borderRadius: '0.5rem',
        }}
      >
        <p style={{ margin: 0 }}>
          Foundation ready. Authentication, branch switcher, and shipment lifecycle modules will connect in Phases 7–9.
        </p>
      </section>
    </main>
  );
}

export function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="*" element={<AdminLanding />} />
      </Routes>
    </BrowserRouter>
  );
}

export default App;
