import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from './App';

describe('Customer Portal & Public Tracker', () => {
  beforeEach(() => {
    window.localStorage.clear();
    document.documentElement.dir = 'ltr';
  });

  it('renders privacy-safe public tracking hero on root route and supports RTL Arabic + Dark Mode', () => {
    window.history.pushState({}, '', '/');
    const qc = new QueryClient();
    render(
      <QueryClientProvider client={qc}>
        <App />
      </QueryClientProvider>
    );

    expect(screen.getByRole('heading', { name: /Track Your Shipment/i })).toBeInTheDocument();
    expect(screen.getByLabelText(/AWB Number/i)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Sign In/i })).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText(/Language/i), { target: { value: 'ar' } });
    expect(document.documentElement.dir).toBe('rtl');
    expect(screen.getByRole('heading', { name: /تتبع شحنتك/i })).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /داكن|Dark/i }));
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
  });

  it('displays sanitized white-label public tracking timeline without PII when AWB is visited', async () => {
    window.history.pushState({}, '', '/track/SF2600000001');
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(
      new Response(
        JSON.stringify({
          awbNumber: 'SF2600000001',
          currentStatus: 'CUSTOMS_CLEARANCE',
          originCity: 'New York',
          destinationCity: 'Frankfurt',
          serviceTypeName: 'International Air',
          bookedAtUtc: '2026-12-02T09:00:00Z',
          deliveredAtUtc: null,
          brandDisplayName: 'GlobalExpress',
          brandPrimaryColor: '#0F766E',
          isInternational: true,
          originCountryCode: 'US',
          destinationCountryCode: 'DE',
          customsStatus: 'IN_CLEARANCE',
          timeline: [{ status: 'BOOKED', locationSummary: 'Origin Hub (New York)', eventUtc: '2026-12-02T09:00:00Z' }],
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
    expect(screen.getByText(/GlobalExpress/i)).toBeInTheDocument();
    expect(screen.getByText(/New York \(US\) → Frankfurt \(DE\)/i)).toBeInTheDocument();
    fetchSpy.mockRestore();
  });
});
