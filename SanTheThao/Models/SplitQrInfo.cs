namespace SanTheThao.Models;

public record SplitQrInfo(string MemberName, decimal Amount, string BankName, string Account,
                          string AccountName, string Memo, byte[] Png);