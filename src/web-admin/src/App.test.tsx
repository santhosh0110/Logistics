import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { App } from './App';

describe('Admin App shell', () => {
  it('renders the ShipFlow Admin Portal heading', () => {
    render(<App />);
    expect(screen.getByRole('heading', { name: /ShipFlow Admin Portal/i })).toBeInTheDocument();
  });
});
