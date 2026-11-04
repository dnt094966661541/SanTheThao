namespace SanTheThao.Models;

public class PaymentUrl
{
    public string Url { get; set; } = "";
    public string TxnRef { get; set; } = "";
    public int SecondsLeft { get; set; }
}

public class PaymentState
{
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public int SecondsLeft { get; set; }
}