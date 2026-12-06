using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels.Api;

public sealed record TransactionItemDto(
    int ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal SubTotal);

public sealed record TransactionSummaryDto(
    int Id,
    string Code,
    DateTime StartTime,
    DateTime EndTime,
    string CustomerName,
    string MachineCode,
    string ServiceName,
    string CashierName,
    decimal TotalPrice,
    decimal AmountPaid,
    decimal Remaining,
    string PaymentStatus,
    string PaymentStatusLabel,
    string Status,
    string StatusLabel);

public sealed record TransactionDetailDto(
    int Id,
    string Code,
    DateTime StartTime,
    DateTime EndTime,
    string CustomerName,
    string MachineCode,
    string ServiceName,
    string CashierName,
    decimal TotalPrice,
    decimal AmountPaid,
    decimal Remaining,
    decimal Change,
    string PaymentStatus,
    string PaymentStatusLabel,
    string Status,
    string StatusLabel,
    IReadOnlyList<TransactionItemDto> Items,
    IReadOnlyList<PaymentDto> Payments,
    uint Version);

public sealed record TransactionItemRequest(
    [param: Range(1, int.MaxValue, ErrorMessage = "Produk wajib dipilih.")]
    int ProductId,
    [param: Range(1, 1000, ErrorMessage = "Jumlah minimal 1.")]
    int Quantity);

public sealed record TransactionPaymentRequest(
    PaymentMethod Method,
    [param: Range(0.01, 99999999, ErrorMessage = "Jumlah pembayaran harus lebih dari 0.")]
    decimal Amount);

public sealed record TransactionCreateRequest(
    [param: Range(1, int.MaxValue, ErrorMessage = "Pelanggan wajib dipilih.")]
    int CustomerId,
    [param: Range(1, int.MaxValue, ErrorMessage = "Mesin wajib dipilih.")]
    int MachineId,
    [param: Range(1, int.MaxValue, ErrorMessage = "Layanan wajib dipilih.")]
    int ServiceId,
    IReadOnlyList<TransactionItemRequest>? Items,
    TransactionPaymentRequest? Payment);

public sealed record TransactionUpdateRequest(
    IReadOnlyList<TransactionItemRequest> Items,
    uint? Version = null);

public sealed record TransactionCreatedDto(
    int Id,
    string Code,
    decimal Total,
    decimal Change);
