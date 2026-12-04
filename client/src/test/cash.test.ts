import { describe, expect, it } from 'vitest';
import { labourPercent, reconcileCash } from '../lib/cash';

describe('reconcileCash', () => {
  it('expected = float + cash sales - payouts', () => {
    expect(reconcileCash(300, 712.5, 12.5, 1000).expectedCash).toBe(1000);
  });

  it('flags a short drawer beyond the $5 tolerance', () => {
    expect(reconcileCash(300, 700, 0, 980)).toEqual({ expectedCash: 1000, overShort: -20, status: 'Short' });
  });

  it('treats small differences as balanced', () => {
    expect(reconcileCash(300, 700, 0, 1004.5).status).toBe('Balanced');
  });

  it('flags an over drawer', () => {
    expect(reconcileCash(300, 700, 0, 1010).status).toBe('Over');
  });
});

describe('labourPercent', () => {
  it('is labour cost divided by sales', () => {
    expect(labourPercent(42.5, 17.6, 3200)).toBe(23.4);
  });

  it('is 0 when there are no sales', () => {
    expect(labourPercent(10, 17.6, 0)).toBe(0);
  });
});
