import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { App } from './App';

describe('Super Admin App shell', () => {
  it('renders the ShipFlow Super Admin Portal heading', () => {
    render(<App />);
    expect(screen.getByRole('heading', { name: /ShipFlow Super Admin Portal/i })).toBeInTheDocument();
  });
});
