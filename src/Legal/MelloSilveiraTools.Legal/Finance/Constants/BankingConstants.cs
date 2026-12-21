namespace MelloSilveiraTools.Legal.Finance.Constants;

/// <summary>
/// Canonical bank statement and open-banking provider identifiers constrained by <c>ck_bank_accounts_provider</c>.
/// </summary>
public static class BankProviders
{
    /// <summary>Manual OFX file import provider.</summary>
    public const string Ofx = "ofx";

    /// <summary>Stone banking API provider.</summary>
    public const string Stone = "stone";

    /// <summary>Open Finance Brazil provider.</summary>
    public const string OpenFinance = "open_finance";

    /// <summary>Manual cash or internal ledger account.</summary>
    public const string Manual = "manual";

    /// <summary>All valid bank provider identifiers.</summary>
    public static readonly string[] All = [Ofx, Stone, OpenFinance, Manual];
}

/// <summary>
/// Canonical bank connection lifecycle statuses constrained by <c>ck_bank_connections_status</c>.
/// </summary>
public static class BankConnectionStatuses
{
    /// <summary>Connection is active and ready for sync.</summary>
    public const string Active = "active";

    /// <summary>Connection encountered a synchronization or authentication error.</summary>
    public const string Error = "error";

    /// <summary>Connection has been explicitly disconnected.</summary>
    public const string Disconnected = "disconnected";

    /// <summary>All valid bank connection statuses.</summary>
    public static readonly string[] All = [Active, Error, Disconnected];
}

/// <summary>
/// Canonical bank statement entry directions constrained by <c>ck_bank_transactions_direction</c>.
/// </summary>
public static class BankTransactionDirections
{
    /// <summary>Inbound credit entry.</summary>
    public const string Credit = "credit";

    /// <summary>Outbound debit entry.</summary>
    public const string Debit = "debit";

    /// <summary>All valid bank transaction directions.</summary>
    public static readonly string[] All = [Credit, Debit];
}

/// <summary>
/// Canonical payment rails constrained by <c>ck_bank_transactions_payment_rail</c>.
/// </summary>
public static class PaymentRails
{
    /// <summary>PIX instant payment rail.</summary>
    public const string Pix = "pix";

    /// <summary>TED interbank transfer.</summary>
    public const string Ted = "ted";

    /// <summary>DOC interbank transfer.</summary>
    public const string Doc = "doc";

    /// <summary>Boleto bancário.</summary>
    public const string Boleto = "boleto";

    /// <summary>Credit or debit card.</summary>
    public const string Card = "card";

    /// <summary>Internal book transfer.</summary>
    public const string Internal = "internal";

    /// <summary>Imported via OFX without a finer-grained rail.</summary>
    public const string Ofx = "ofx";

    /// <summary>Any other payment rail.</summary>
    public const string Other = "other";

    /// <summary>All valid payment rails.</summary>
    public static readonly string[] All = [Pix, Ted, Doc, Boleto, Card, Internal, Ofx, Other];
}

/// <summary>
/// Canonical reconciliation adjustment reasons constrained by <c>ck_financial_reconciliations_adjustment_reason</c>.
/// </summary>
public static class AdjustmentReasons
{
    /// <summary>Interest or late-payment penalty.</summary>
    public const string JurosMulta = "juros_multa";

    /// <summary>Bank fee or payment gateway tariff.</summary>
    public const string TarifaBancaria = "tarifa_bancaria";

    /// <summary>Commercial or early-payment discount.</summary>
    public const string Desconto = "desconto";

    /// <summary>Partial payment leaving an open balance.</summary>
    public const string PagamentoParcial = "pagamento_parcial";

    /// <summary>All valid adjustment reasons.</summary>
    public static readonly string[] All = [JurosMulta, TarifaBancaria, Desconto, PagamentoParcial];
}

/// <summary>
/// Canonical reconciliation statuses constrained by <c>ck_bank_transactions_reconciliation_status</c>.
/// </summary>
public static class ReconciliationStatuses
{
    /// <summary>Awaiting reconciliation.</summary>
    public const string Pending = "pending";

    /// <summary>Fully reconciled.</summary>
    public const string Reconciled = "reconciled";

    /// <summary>Explicitly ignored by finance staff.</summary>
    public const string Ignored = "ignored";

    /// <summary>Partially allocated with open remainder.</summary>
    public const string Partial = "partial";

    /// <summary>All valid reconciliation statuses.</summary>
    public static readonly string[] All = [Pending, Reconciled, Ignored, Partial];
}

/// <summary>
/// Canonical reconciliation match types constrained by <c>ck_financial_reconciliations_match_type</c>.
/// </summary>
public static class ReconciliationMatchTypes
{
    /// <summary>Automatically matched by exact external charge identifier.</summary>
    public const string Auto = "auto";

    /// <summary>Manually confirmed by a finance operator.</summary>
    public const string Manual = "manual";

    /// <summary>All valid reconciliation match types.</summary>
    public static readonly string[] All = [Auto, Manual];
}

/// <summary>
/// Canonical webhook inbox statuses constrained by <c>ck_webhook_events_status</c>.
/// </summary>
public static class WebhookStatuses
{
    /// <summary>Queued and waiting for inbox processing.</summary>
    public const string Pending = "pending";

    /// <summary>Successfully processed.</summary>
    public const string Processed = "processed";

    /// <summary>Processing failed.</summary>
    public const string Failed = "failed";

    /// <summary>All valid webhook inbox statuses.</summary>
    public static readonly string[] All = [Pending, Processed, Failed];
}
