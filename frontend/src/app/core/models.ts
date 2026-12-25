export type Role = 'Owner' | 'Manager' | 'Cashier';
export interface Session { id: number; userName: string; fullName: string; role: Role; language: Lang; mustChangePassword: boolean; permissions: string[]; email: string | null; pendingEmail: string | null }
export type Lang = 'en' | 'ar';
export interface Paged<T> { items: T[]; totalCount: number; page: number; pageSize: number }
export interface MoneyTotal { currencyCode: string; total: number; count: number }
export interface PagedWithTotals<T> { page: Paged<T>; totals: MoneyTotal[] }
export interface Currency { code: string; symbol: string; symbolAr: string; decimals: number }
export interface Settings { currency: Currency; currencies: Currency[] }

export interface MenuItem { id: number; name: string; category: string; price: number; description: string | null; photoName: string | null; hasRecipe: boolean; isDeleted: boolean; version: string }
export interface Material { id: number; name: string; category: string; unit: string; quantity: number; lowStockThreshold: number; isLow: boolean; isDeleted: boolean }
export interface Movement { id: number; atUtc: string; material: string; unit: string; type: string; change: number; balanceAfter: number; reason: string | null; billNumber: number | null; purchaseId: number | null; userName: string | null }
export interface Recipe { id: number; menuItemId: number; item: string; rawMaterialId: number; material: string; unit: string; quantityNeeded: number; isDeleted: boolean }
export interface Bill { id: number; number: number; atUtc: string; cashierName: string; cashierId: number; total: number; currencyCode: string; paymentMethod: 'Cash' | 'Card'; isVoided: boolean; voidedAtUtc: string | null; voidReason: string | null; wasPrepared: boolean | null; stockOverridden: boolean }
export interface BillLine { itemName: string; unitPrice: number; quantity: number; lineTotal: number }
export interface BillDetail { bill: Bill; cashReceived: number | null; changeDue: number | null; lines: BillLine[] }
export interface Shortage { materialId: number; material: string; unit: string; needed: number; available: number }
export interface Purchase { id: number; atUtc: string; material: string; category: string; quantity: number; unit: string; unitPrice: number; total: number; currencyCode: string; buyerName: string; notes: string | null; isReversed: boolean; reversedAtUtc: string | null; reversalReason: string | null }
export interface DiningTable { id: number; number: number; isDeleted: boolean }
export interface Booking { id: number; tableId: number; tableNumber: number; customerName: string; startUtc: string; endUtc: string; notes: string | null; isCancelled: boolean; version: string }
export interface BestSale { menuItemId: number; item: string; photoName: string | null; category: string; quantity: number; total: number; firstSaleUtc: string; lastSaleUtc: string; isDeleted: boolean }
export interface BestSalesReport { page: Paged<BestSale>; currencyCode: string; totalQuantity: number; total: number; currencies: string[] }
export interface User { id: number; userName: string; fullName: string; email: string | null; role: Role; isActive: boolean; isLocked: boolean; mustChangePassword: boolean; createdAtUtc: string; isDeleted: boolean }
export interface AuditRow { id: number; atUtc: string; userName: string | null; approvedBy: string | null; action: string; entityType: string; entityId: string | null; billNumber: number | null; traceId: string | null; ipAddress: string | null; details: { field: string; oldValue: string | null; newValue: string | null }[] }
export interface LogRow { atUtc: string; level: string; message: string; exception: string | null; traceId: string | null; user: string | null; source: string | null; properties: Record<string, string> }
export interface OrderDraft { idempotencyKey: string; lines: { menuItemId: number; quantity: number }[] }
