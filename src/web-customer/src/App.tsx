import { BrowserRouter, Route, Routes } from 'react-router-dom';

function CustomerHome() {
  return (
    <main style={{ padding: '2rem', maxWidth: '960px', margin: '0 auto' }}>
      <header style={{ borderBottom: '1px solid var(--sf-border)', paddingBottom: '1rem' }}>
        <h1 style={{ color: 'var(--sf-brand-primary)', margin: 0 }}>ShipFlow Customer Portal</h1>
        <p style={{ color: 'var(--sf-text-muted)', marginTop: '0.5rem' }}>
          Self-service shipment booking, rate estimation, and privacy-safe public AWB tracking.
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
          Foundation ready. Public tracking (/track/:awb) and booking modules will connect in Phases 7–9.
        </p>
      </section>
    </main>
  );
}

export function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="*" element={<CustomerHome />} />
      </Routes>
    </BrowserRouter>
  );
}

export default App;
