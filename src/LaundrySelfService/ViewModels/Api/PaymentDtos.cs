using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels.Api;

public sealed record PaymentDto(
    int Id,
    int TransactionId,
    string TransactionCode,
    string Method,
    string MethodLabel,
    decimal AmountPaid,
    DateTime PaidAt);

public sealed record PaymentCreateRequest(
    [param: Range(1, int.MaxValue, ErrorMessage = "Transaksi wajib dipilih.")]
    int TransactionId,
    PaymentMethod Method,
    [param: Range(0.01, 99999999, ErrorMessage = "Jumlah pembayaran harus lebih dari 0.")]
    decimal Amount);

public sealed record PaymentCreatedDto(
    int PaymentId,
    decimal AmountPaid,
    decimal Remaining,
    decimal Change,
    string Status);
