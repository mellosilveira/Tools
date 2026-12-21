using MelloSilveiraTools.Legal.Finance.Constants;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Fast, zero-dependency, Native AOT-compatible parser for Brazilian bank statements
/// supporting both <b>OFX 1.x SGML</b> (unclosed leaf tags) and <b>OFX 2.x XML</b>.
/// </summary>
public static partial class OfxStatementParser
{
    private const string FormatSgml = "sgml-1.x";
    private const string FormatXml = "xml-2.x";

    /// <summary>
    /// Parses an OFX stream using UTF-8 with Latin-1 fallback for legacy Brazilian bank exports.
    /// </summary>
    /// <param name="stream">Input stream containing OFX 1.x SGML or OFX 2.x XML content.</param>
    /// <param name="cancellationToken">Token used to cancel reading.</param>
    /// <returns>Normalized parsed statement containing transactions and optional ledger balance.</returns>
    public static async Task<OfxParsedStatement> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using MemoryStream buffer = new();
        await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        byte[] bytes = buffer.ToArray();
        string content = DecodeOfxBytes(bytes);
        return Parse(content);
    }

    /// <summary>
    /// Parses an OFX statement text string (either OFX 1.x SGML or OFX 2.x XML).
    /// </summary>
    /// <param name="content">Raw OFX document text.</param>
    /// <returns>Normalized parsed statement containing transactions and optional ledger balance.</returns>
    public static OfxParsedStatement Parse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return new OfxParsedStatement(FormatSgml, null, null, null, null, null, []);

        string trimmed = content.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        bool looksLikeXml = trimmed.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("</STMTTRN>", StringComparison.OrdinalIgnoreCase);

        if (looksLikeXml)
        {
            OfxParsedStatement? xmlParsed = TryParseXml(trimmed);
            if (xmlParsed is not null)
                return xmlParsed;
        }

        return ParseSgml(trimmed);
    }

    /// <summary>
    /// Parses Brazilian or invariant monetary amounts (handling both <c>,</c> and <c>.</c> decimal/thousand separators)
    /// into exact <see cref="decimal"/> values rounded to 2 decimal places.
    /// </summary>
    /// <param name="rawAmount">Raw OFX <c>TRNAMT</c> or <c>BALAMT</c> token.</param>
    /// <param name="amount">Parsed signed decimal value.</param>
    /// <returns><see langword="true"/> when parsing succeeded.</returns>
    public static bool TryParseOfxAmount(string? rawAmount, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(rawAmount))
            return false;

        string cleaned = rawAmount.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
        int lastComma = cleaned.LastIndexOf(',');
        int lastDot = cleaned.LastIndexOf('.');

        string normalized;
        if (lastComma >= 0 && lastDot >= 0)
        {
            if (lastComma > lastDot)
            {
                // Brazilian format: 1.234,56 -> 1234.56
                normalized = cleaned.Replace(".", string.Empty, StringComparison.Ordinal)
                    .Replace(',', '.');
            }
            else
            {
                // US format: 1,234.56 -> 1234.56
                normalized = cleaned.Replace(",", string.Empty, StringComparison.Ordinal);
            }
        }
        else if (lastComma >= 0)
        {
            // Single comma format: 1234,56 -> 1234.56
            normalized = cleaned.Replace(',', '.');
        }
        else
        {
            normalized = cleaned;
        }

        bool parsed = decimal.TryParse(
            normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out decimal value);

        if (!parsed)
            return false;

        amount = Math.Round(value, 2, MidpointRounding.AwayFromZero);
        return true;
    }

    /// <summary>
    /// Parses an OFX <c>DTPOSTED</c>/<c>DTASOF</c> timestamp such as <c>20261215</c>, <c>20261215120000</c>,
    /// or <c>20261215120000[-3:BRT]</c> into a UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="rawDate">Raw OFX date token.</param>
    /// <param name="result">Parsed UTC timestamp.</param>
    /// <returns><see langword="true"/> when parsing succeeded.</returns>
    public static bool TryParseOfxDate(string? rawDate, out DateTimeOffset result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(rawDate))
            return false;

        string trimmed = rawDate.Trim();
        TimeSpan offset = TimeSpan.Zero;

        int bracketStart = trimmed.IndexOf('[');
        string core = trimmed;
        if (bracketStart >= 0)
        {
            core = trimmed[..bracketStart];
            int bracketEnd = trimmed.IndexOf(']', bracketStart + 1);
            if (bracketEnd > bracketStart)
            {
                string tzSpec = trimmed[(bracketStart + 1)..bracketEnd];
                int colonIndex = tzSpec.IndexOf(':');
                string offsetPart = colonIndex >= 0 ? tzSpec[..colonIndex] : tzSpec;
                if (decimal.TryParse(offsetPart, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal hours))
                    offset = TimeSpan.FromHours((double)hours);
            }
        }

        if (core.EndsWith('Z'))
            core = core[..^1];

        int dotIndex = core.IndexOf('.');
        if (dotIndex >= 0)
            core = core[..dotIndex];

        if (core.Length >= 14
            && int.TryParse(core[..4], NumberStyles.None, CultureInfo.InvariantCulture, out int y14)
            && int.TryParse(core[4..6], NumberStyles.None, CultureInfo.InvariantCulture, out int m14)
            && int.TryParse(core[6..8], NumberStyles.None, CultureInfo.InvariantCulture, out int d14)
            && int.TryParse(core[8..10], NumberStyles.None, CultureInfo.InvariantCulture, out int h14)
            && int.TryParse(core[10..12], NumberStyles.None, CultureInfo.InvariantCulture, out int min14)
            && int.TryParse(core[12..14], NumberStyles.None, CultureInfo.InvariantCulture, out int s14))
        {
            DateTimeOffset dto = new(y14, m14, d14, h14, min14, s14, offset);
            result = dto.ToUniversalTime();
            return true;
        }

        if (core.Length >= 8
            && int.TryParse(core[..4], NumberStyles.None, CultureInfo.InvariantCulture, out int y8)
            && int.TryParse(core[4..6], NumberStyles.None, CultureInfo.InvariantCulture, out int m8)
            && int.TryParse(core[6..8], NumberStyles.None, CultureInfo.InvariantCulture, out int d8))
        {
            DateTimeOffset dto = new(y8, m8, d8, 0, 0, 0, offset);
            result = dto.ToUniversalTime();
            return true;
        }

        return DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out result);
    }

    private static OfxParsedStatement? TryParseXml(string content)
    {
        int ofxStart = content.IndexOf("<OFX", StringComparison.OrdinalIgnoreCase);
        if (ofxStart < 0)
            return null;

        string xmlSlice = content[ofxStart..];
        XDocument doc;
        try
        {
            doc = XDocument.Parse(xmlSlice);
        }
        catch
        {
            return null;
        }

        string? bankId = FindElementValue(doc, "BANKID");
        string? accountId = FindElementValue(doc, "ACCTID");
        string? currency = FindElementValue(doc, "CURDEF");

        decimal? ledgerBalance = null;
        DateTimeOffset? ledgerDate = null;
        XElement? ledgerBalElement = doc.Descendants().FirstOrDefault(static e => string.Equals(e.Name.LocalName, "LEDGERBAL", StringComparison.OrdinalIgnoreCase));
        if (ledgerBalElement is not null)
        {
            string? rawBal = FindChildValue(ledgerBalElement, "BALAMT");
            if (TryParseOfxAmount(rawBal, out decimal parsedBal))
                ledgerBalance = parsedBal;

            string? rawBalDate = FindChildValue(ledgerBalElement, "DTASOF");
            if (TryParseOfxDate(rawBalDate, out DateTimeOffset parsedBalDate))
                ledgerDate = parsedBalDate;
        }

        List<BankStatementEntry> entries = [];
        IEnumerable<XElement> nodes = doc.Descendants().Where(static e => string.Equals(e.Name.LocalName, "STMTTRN", StringComparison.OrdinalIgnoreCase));
        foreach (XElement node in nodes)
        {
            BankStatementEntry? entry = BuildEntry(
                FindChildValue(node, "FITID"),
                FindChildValue(node, "TRNTYPE"),
                FindChildValue(node, "DTPOSTED"),
                FindChildValue(node, "TRNAMT"),
                FindChildValue(node, "NAME"),
                FindChildValue(node, "MEMO"));

            if (entry is not null)
                entries.Add(entry);
        }

        return new OfxParsedStatement(FormatXml, bankId, accountId, currency, ledgerBalance, ledgerDate, entries);
    }

    private static OfxParsedStatement ParseSgml(string content)
    {
        int ofxStart = content.IndexOf("<OFX>", StringComparison.OrdinalIgnoreCase);
        string body = ofxStart >= 0 ? content[ofxStart..] : content;

        string? bankId = ExtractSgmlTag(body, "BANKID");
        string? accountId = ExtractSgmlTag(body, "ACCTID");
        string? currency = ExtractSgmlTag(body, "CURDEF");

        decimal? ledgerBalance = null;
        DateTimeOffset? ledgerDate = null;
        Match ledgerMatch = LedgerBalBlockRegex().Match(body);
        if (ledgerMatch.Success)
        {
            string ledgerBlock = ledgerMatch.Groups[1].Value;
            string? rawBal = ExtractSgmlTag(ledgerBlock, "BALAMT");
            if (TryParseOfxAmount(rawBal, out decimal parsedBal))
                ledgerBalance = parsedBal;

            string? rawBalDate = ExtractSgmlTag(ledgerBlock, "DTASOF");
            if (TryParseOfxDate(rawBalDate, out DateTimeOffset parsedBalDate))
                ledgerDate = parsedBalDate;
        }

        List<BankStatementEntry> entries = [];
        MatchCollection matches = StmtTrnBlockRegex().Matches(body);
        foreach (Match match in matches)
        {
            string block = match.Groups[1].Value;
            BankStatementEntry? entry = BuildEntry(
                ExtractSgmlTag(block, "FITID"),
                ExtractSgmlTag(block, "TRNTYPE"),
                ExtractSgmlTag(block, "DTPOSTED"),
                ExtractSgmlTag(block, "TRNAMT"),
                ExtractSgmlTag(block, "NAME"),
                ExtractSgmlTag(block, "MEMO"));

            if (entry is not null)
                entries.Add(entry);
        }

        return new OfxParsedStatement(FormatSgml, bankId, accountId, currency, ledgerBalance, ledgerDate, entries);
    }

    private static BankStatementEntry? BuildEntry(
        string? fitId,
        string? trnType,
        string? rawDate,
        string? rawAmount,
        string? name,
        string? memo)
    {
        if (!TryParseOfxAmount(rawAmount, out decimal signedAmount))
            return null;

        if (!TryParseOfxDate(rawDate, out DateTimeOffset occurredAt))
            return null;

        string resolvedFitId = !string.IsNullOrWhiteSpace(fitId)
            ? fitId.Trim()
            : $"{occurredAt:yyyyMMddHHmmss}_{signedAmount.ToString(CultureInfo.InvariantCulture)}_{Math.Abs((memo ?? name ?? string.Empty).GetHashCode(StringComparison.Ordinal))}";

        string direction = ResolveDirection(signedAmount, trnType);
        decimal absoluteAmount = Math.Abs(signedAmount);
        string? combinedDescription = CombineDescription(name, memo);
        string paymentRail = InferPaymentRail(trnType, combinedDescription);
        string? counterpartyDocument = ExtractDocumentDigits(combinedDescription);

        OfxRawLinePayload rawLine = new(
            resolvedFitId,
            trnType?.Trim(),
            rawDate?.Trim() ?? string.Empty,
            signedAmount,
            name?.Trim(),
            memo?.Trim());

        string rawJson = JsonSerializer.Serialize(rawLine, LegalIntegrationsJsonContext.Default.OfxRawLinePayload);

        return new BankStatementEntry(
            resolvedFitId,
            occurredAt,
            absoluteAmount,
            direction,
            paymentRail,
            name?.Trim(),
            counterpartyDocument,
            combinedDescription,
            null,
            rawJson);
    }

    private static string ResolveDirection(decimal signedAmount, string? trnType)
    {
        if (signedAmount < 0m)
            return BankTransactionDirections.Debit;

        if (signedAmount > 0m)
            return BankTransactionDirections.Credit;

        if (trnType is not null && trnType.Trim().Equals("DEBIT", StringComparison.OrdinalIgnoreCase))
            return BankTransactionDirections.Debit;

        return BankTransactionDirections.Credit;
    }

    private static string? CombineDescription(string? name, string? memo)
    {
        string trimmedName = name?.Trim() ?? string.Empty;
        string trimmedMemo = memo?.Trim() ?? string.Empty;

        if (trimmedName.Length == 0 && trimmedMemo.Length == 0)
            return null;

        if (trimmedName.Length == 0)
            return trimmedMemo;

        if (trimmedMemo.Length == 0 || string.Equals(trimmedName, trimmedMemo, StringComparison.OrdinalIgnoreCase))
            return trimmedName;

        return $"{trimmedName} - {trimmedMemo}";
    }

    private static string InferPaymentRail(string? trnType, string? description)
    {
        string haystack = $"{trnType} {description}".ToUpperInvariant();
        if (haystack.Contains("PIX", StringComparison.Ordinal))
            return PaymentRails.Pix;

        if (haystack.Contains("TED", StringComparison.Ordinal))
            return PaymentRails.Ted;

        if (haystack.Contains("DOC", StringComparison.Ordinal))
            return PaymentRails.Doc;

        if (haystack.Contains("BOLETO", StringComparison.Ordinal) || haystack.Contains("TITULO", StringComparison.Ordinal))
            return PaymentRails.Boleto;

        if (haystack.Contains("CARTAO", StringComparison.Ordinal) || haystack.Contains("CARD", StringComparison.Ordinal))
            return PaymentRails.Card;

        return PaymentRails.Ofx;
    }

    private static string? ExtractDocumentDigits(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return null;

        Match match = CpfCnpjRegex().Match(description);
        if (!match.Success)
            return null;

        string digits = OnlyDigitsRegex().Replace(match.Value, string.Empty);
        if (digits.Length is 11 or 14)
            return digits;

        return null;
    }

    private static string? ExtractSgmlTag(string block, string tagName)
    {
        string openToken = $"<{tagName}>";
        int start = block.IndexOf(openToken, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
            return null;

        int valueStart = start + openToken.Length;
        int nextTag = block.IndexOf('<', valueStart);
        int lineBreak = block.IndexOfAny(['\r', '\n'], valueStart);

        int valueEnd;
        if (nextTag < 0 && lineBreak < 0)
            valueEnd = block.Length;
        else if (nextTag < 0)
            valueEnd = lineBreak;
        else if (lineBreak < 0)
            valueEnd = nextTag;
        else
            valueEnd = Math.Min(nextTag, lineBreak);

        string raw = block[valueStart..valueEnd].Trim();
        return raw.Length == 0 ? null : raw;
    }

    private static string? FindElementValue(XDocument doc, string localName)
    {
        XElement? element = doc.Descendants().FirstOrDefault(e => string.Equals(e.Name.LocalName, localName, StringComparison.OrdinalIgnoreCase));
        string? value = element?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static string? FindChildValue(XElement parent, string localName)
    {
        XElement? element = parent.Elements().FirstOrDefault(e => string.Equals(e.Name.LocalName, localName, StringComparison.OrdinalIgnoreCase));
        string? value = element?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static string DecodeOfxBytes(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        try
        {
            UTF8Encoding strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return strictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    [GeneratedRegex(@"<STMTTRN>(.*?)(?:</STMTTRN>|(?=<STMTTRN>)|(?=</BANKTRANLIST>)|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex StmtTrnBlockRegex();

    [GeneratedRegex(@"<LEDGERBAL>(.*?)(?:</LEDGERBAL>|(?=<AVAILBAL>)|(?=</STMTRS>)|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex LedgerBalBlockRegex();

    [GeneratedRegex(@"(?<!\d)(?:\d{2}\.?\d{3}\.?\d{3}/?\d{4}-?\d{2}|\d{3}\.?\d{3}\.?\d{3}-?\d{2})(?!\d)")]
    private static partial Regex CpfCnpjRegex();

    [GeneratedRegex(@"\D+")]
    private static partial Regex OnlyDigitsRegex();
}
