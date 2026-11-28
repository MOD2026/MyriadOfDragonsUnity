using System.Collections.Generic;
namespace MyriadOfDragons.CloudCode.Account;
public sealed class AccountDeletionRequest { public string? RequestId { get; set; } public bool Confirmation { get; set; } public long ExpectedStateVersion { get; set; } }
public sealed class AccountDeletionStatusRequest { public string? RequestId { get; set; } }
public sealed class AccountDataExportRequest { public string? RequestId { get; set; } public bool Confirmation { get; set; } }
public sealed class AccountAuthorityResult { public bool Success { get; set; } public string State { get; set; } = "Unavailable"; public string ErrorCode { get; set; } = string.Empty; public string? RequestId { get; set; } public string? ReceiptId { get; set; } public long ServerUtcMs { get; set; } public long StateVersion { get; set; } public string? ExportRequestId { get; set; } public List<string> RetainedCategories { get; set; } = new(); }
