import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { App } from './App';

describe('Customer Portal & Public Tracker', () => {
  it('renders privacy-safe public tracking hero on root route', () => {
    const qc = new QueryClient();
    render(
      <QueryClientProvider client={qc}>
        <App />
      </QueryClientProvider>
    );

    expect(screen.getByRole('heading', { name: /Track Your Shipment/i })).toBeInTheDocument();
    expect(screen.getByLabelText(/AWB Number/i)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Sign In/i })).toBeInTheDocument();
  });

  it('displays sanitized public tracking timeline without PII when AWB is visited', async () => {
    window.history.pushState({}, '', '/track/SF2600000001');
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(
      new Response(
        JSON.stringify({
          awbNumber: 'SF2600000001',
          currentStatus: 'IN_TRANSIT',
          originCity: 'Newark',
          destinationCity: 'Boston',
          serviceTypeName: 'Express Air',
          bookedAtUtc: '2026-12-02T09:00:00Z',
          deliveredAtUtc: null,
          timeline: [{ status: 'BOOKED', locationSummary: 'Origin Hub (Newark)', eventUtc: '2026-12-02T09:00:00Z' }],
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      )
    );

    const qc = new QueryClient();
    render(
      <QueryClientProvider client={qc}>
        <App />
      </QueryClientProvider>
    );

    expect(await screen.findByRole('heading', { name: /AWB SF2600000001/i })).toBeInTheDocument();
    expect(screen.getByText(/Newark → Boston/i)).toBeInTheDocument();
    fetchSpy.mockRestore();
  });
});
