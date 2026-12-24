namespace AlTajerPro.Models;

public sealed class User
{
    public long Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

public sealed class Item
{
    public long Id { get; set; }
    public string? Sku { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = "unit";
    public string? Barcode { get; set; }
    public decimal Cost { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal DozenPrice { get; set; }
    public int UnitsPerDozen { get; set; } = 12;
    public decimal Stock { get; set; }
    public decimal ReorderLevel { get; set; }
    public bool QuickItem { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

public sealed class Customer
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class Invoice
{
    public long Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public long? CustomerId { get; set; }
    public long? UserId { get; set; }
    public DateTime InvoiceDate { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Total { get; set; }
    public string? Notes { get; set; }
}

public sealed class InvoiceLine
{
    public long Id { get; set; }
    public long InvoiceId { get; set; }
    public long ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class InvoiceLineDraft
{
    public long ItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public int UnitMultiplier { get; set; } = 1;
    public string Unit { get; set; } = "قطعة";
}

public sealed class CreateInvoiceRequest
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public long? CustomerId { get; set; }
    public long? UserId { get; set; }
    public DateTime InvoiceDate { get; set; } = DateTime.Now;
    public string? Notes { get; set; }
    public decimal PaidAmount { get; set; }
    public string PaymentMethod { get; set; } = "نقدي";
    public string? OverpaymentDisposition { get; set; }
    public IReadOnlyCollection<InvoiceLineDraft> Lines { get; set; } = Array.Empty<InvoiceLineDraft>();
}

public sealed class InstallmentContract
{
    public long Id { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public long InvoiceId { get; set; }
    public long? CustomerId { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DownPayment { get; set; }
    public int InstallmentCount { get; set; }
    public DateTime StartDate { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed class InstallmentPayment
{
    public long Id { get; set; }
    public long ContractId { get; set; }
    public DateTime DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public DateTime? PaidAt { get; set; }
    public string Status { get; set; } = "Due";
}

public sealed class CashVoucher
{
    public long Id { get; set; }
    public string VoucherNumber { get; set; } = string.Empty;
    public string VoucherType { get; set; } = "Receipt";
    public long? CustomerId { get; set; }
    public long? InvoiceId { get; set; }
    public long? UserId { get; set; }
    public decimal Amount { get; set; }
    public DateTime VoucherDate { get; set; }
    public string? Description { get; set; }
}
