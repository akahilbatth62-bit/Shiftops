import type { CashStatus } from '../api/types';

/**
 * Client-side mirror of the API's CashReconciliation rule, used for the LIVE preview
 * while a supervisor types. The server recalculates on submit and is the source of truth.
 */
export function reconcileCash(
  openingFloat: number,
  cashSales: number,
  payouts: number,
  countedCash: number,
  tolerance = 5,
): { expectedCash: number; overShort: number; status: CashStatus } {
  const round = (n: number) => Math.round(n * 100) / 100;
  const expectedCash = round(openingFloat + cashSales - payouts);
  const overShort = round(countedCash - expectedCash);
  const status: CashStatus = Math.abs(overShort) <= tolerance ? 'Balanced' : overShort > 0 ? 'Over' : 'Short';
  return { expectedCash, overShort, status };
}

/** Labour cost as a % of sales; 0 when there were no sales (never divide by zero). */
export function labourPercent(hours: number, rate: number, sales: number): number {
  if (sales <= 0) return 0;
  return Math.round(((hours * rate) / sales) * 1000) / 10;
}
