// TypeScript mirrors of the API's C# DTOs (see src/ShiftOps.Api/DTOs).

export type Role = 'Manager' | 'Supervisor' | 'Crew';
export type ItemCategory = 'Buns' | 'Patties' | 'Produce' | 'Sauces' | 'Packaging' | 'Beverages';
export type ShiftType = 'Open' | 'Mid' | 'Close';
export type WasteReason = 'Expired' | 'Dropped' | 'Overcooked' | 'CustomerReturn';
export type OrderStatus = 'Draft' | 'Submitted' | 'Received';
export type ChecklistPhase = 'Opening' | 'Closing';
export type CashStatus = 'Balanced' | 'Over' | 'Short';

export const categories: ItemCategory[] = ['Buns', 'Patties', 'Produce', 'Sauces', 'Packaging', 'Beverages'];
export const shifts: ShiftType[] = ['Open', 'Mid', 'Close'];
export const wasteReasons: WasteReason[] = ['Expired', 'Dropped', 'Overcooked', 'CustomerReturn'];

export interface User { id: number; username: string; displayName: string; role: Role }
export interface LoginResponse { token: string; expiresAtUtc: string; user: User }

export interface InventoryItem {
  id: number; name: string; category: ItemCategory; unit: string; parLevel: number; currentCount: number;
  unitCost: number; caseSize: number; isActive: boolean; isLowStock: boolean; stockValue: number;
}
export interface LowStockItem { id: number; name: string; category: ItemCategory; unit: string; parLevel: number; currentCount: number; shortfall: number }

export interface InventoryCountLine { inventoryItemId: number; itemName: string; unit: string; systemQuantity: number; countedQuantity: number; variance: number; varianceCost: number }
export interface InventoryCount { id: number; businessDate: string; shift: ShiftType; countedBy: string; createdAtUtc: string; notes?: string; totalVarianceCost: number; lines: InventoryCountLine[] }

export interface WasteEntry {
  id: number; inventoryItemId: number; itemName: string; unit: string; quantity: number; reason: WasteReason; shift: ShiftType;
  businessDate: string; unitCost: number; totalCost: number; loggedBy: string; createdAtUtc: string; notes?: string;
}
export interface WasteSummary {
  from: string; to: string; totalCost: number; totalEntries: number;
  daily: { date: string; totalCost: number; entries: number }[];
  weekly: { weekStart: string; totalCost: number; entries: number }[];
  byReason: { reason: WasteReason; totalCost: number; entries: number }[];
  topItems: { inventoryItemId: number; itemName: string; quantity: number; totalCost: number }[];
}

export interface SupplyOrderLine {
  id: number; inventoryItemId: number; itemName: string; category: ItemCategory; unit: string; currentCount: number; parLevel: number;
  caseSize: number; suggestedQuantity: number; quantity: number; receivedQuantity?: number | null; unitCost: number; lineTotal: number;
}
export interface SupplyOrder {
  id: number; status: OrderStatus; createdAtUtc: string; createdBy: string; submittedAtUtc?: string | null; receivedAtUtc?: string | null;
  notes?: string | null; total: number; lineCount: number; lines: SupplyOrderLine[];
}

export interface ChecklistTask { id: number; phase: ChecklistPhase; description: string; sortOrder: number }
export interface ChecklistItem { id: number; phase: ChecklistPhase; description: string; isCompleted: boolean }

export interface ShiftReport {
  id: number; businessDate: string; shift: ShiftType; status: 'Submitted' | 'Reviewed'; supervisor: string;
  salesTotal: number; cashSales: number; openingFloat: number; payouts: number; expectedCash: number; countedCash: number;
  overShort: number; cashStatus: CashStatus; labourHours: number; hourlyRate: number; labourCost: number; labourPercent: number;
  checklistCompleted: number; checklistTotal: number; notes?: string | null; submittedAtUtc: string;
  reviewedBy?: string | null; reviewedAtUtc?: string | null; managerComment?: string | null; checklist: ChecklistItem[];
}

export interface DailyMetric { date: string; sales: number; labourCost: number; labourPercent: number; wasteCost: number; wastePercent: number }
export interface Dashboard {
  storeName: string;
  today: { date: string; sales: number; labourCost: number; labourPercent: number; wasteCost: number; wastePercent: number; shiftReportsSubmitted: number };
  period: { days: number; sales: number; labourCost: number; labourPercent: number; wasteCost: number; wastePercent: number };
  lowStock: LowStockItem[];
  recentShiftReports: { id: number; businessDate: string; shift: string; status: string; supervisor: string; salesTotal: number; overShort: number; labourPercent: number }[];
  daily: DailyMetric[];
}

/** RFC 7807 problem details returned by the API for every error. */
export interface ProblemDetails { title?: string; status?: number; detail?: string; errors?: Record<string, string[]> }
