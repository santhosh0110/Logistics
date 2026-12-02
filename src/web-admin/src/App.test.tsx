import { fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from './App';

describe('ShipFlow Admin Operations Portal', () => {
  beforeEach(() => {
    window.localStorage.clear();
    vi.restoreAllMocks();
  });

  it('redirects unauthenticated visitors to the Admin Login screen', async () => {
    window.history.pushState({}, '', '/shipments');
    render(<App />);
    expect(await screen.findByRole('heading', { name: /ShipFlow Admin Portal/i })).toBeInTheDocument();
  });

  it('navigates from login to Company Onboarding form', async () => {
    window.history.pushState({}, '', '/login');
    render(<App />);
    const link = await screen.findByRole('link', { name: /Register Tenant Company/i });
    fireEvent.click(link);
    expect(await screen.findByRole('heading', { name: /Register Logistics Company/i })).toBeInTheDocument();
  });

  it('displays API error message when admin login fails', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(
        new Response(
          JSON.stringify({
            errorCode: 'INVALID_CREDENTIALS',
            detail: 'Invalid email or password.',
          }),
          { status: 401, headers: { 'Content-Type': 'application/json' } }
        )
      )
    );

    window.history.pushState({}, '', '/login');
    render(<App />);

    fireEvent.change(await screen.findByLabelText(/Email/i), { target: { value: 'ops@shipflow.local' } });
    fireEvent.change(screen.getByLabelText(/Password/i), { target: { value: 'WrongPassword' } });
    fireEvent.click(screen.getByRole('button', { name: /Sign In/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/Invalid email or password/i);
  });
});
