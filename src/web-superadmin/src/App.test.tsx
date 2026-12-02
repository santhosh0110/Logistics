import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { App } from './App';

describe('Super Admin Portal', () => {
  it('redirects unauthenticated visitors to Super Admin Login and validates form input', async () => {
    const qc = new QueryClient();
    render(
      <QueryClientProvider client={qc}>
        <App />
      </QueryClientProvider>
    );

    expect(screen.getByRole('heading', { name: /ShipFlow Super Admin Portal/i })).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Sign In/i }));
    expect(await screen.findByRole('alert')).toHaveTextContent(/Valid email required/i);
  });
});
