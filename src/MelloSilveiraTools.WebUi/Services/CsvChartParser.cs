using MelloSilveiraTools.WebUi.Models;
using System.Globalization;

namespace MelloSilveiraTools.WebUi.Services;

/// <summary>
/// Pure client-side CSV parsers used solely for ECharts rendering of server-generated artifacts.
/// </summary>
public static class CsvChartParser
{
    /// <summary>Parses stress-strain CSV rows from experimental or simulated output files.</summary>
    /// <param name="csvContent">Raw CSV text returned by the backend.</param>
    /// <returns>Parsed chart data points.</returns>
    public static List<ChartDataPoint> ParseStressStrainCsv(string csvContent)
    {
        List<ChartDataPoint> points = [];
        using StringReader reader = new(csvContent);
        string? header = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(header))
            return points;

        header = StripBom(header);
        char delimiter = header.Contains(';') ? ';' : ',';
        string[] columns = header.Split(delimiter);

        int timeIdx = FindColumn(columns, static c => c.Equals("Time", StringComparison.OrdinalIgnoreCase));
        int strainIdx = FindColumn(columns, static c =>
            c.Contains("Strain", StringComparison.OrdinalIgnoreCase)
            && !c.Contains("Rate", StringComparison.OrdinalIgnoreCase)
            && !c.Contains("Acceleration", StringComparison.OrdinalIgnoreCase));
        int stressIdx = FindColumn(columns, static c =>
            c.Contains("Stress", StringComparison.OrdinalIgnoreCase)
            && !c.Contains("Rate", StringComparison.OrdinalIgnoreCase)
            && !c.Contains("Acceleration", StringComparison.OrdinalIgnoreCase));
        int segmentIdx = FindColumn(columns, static c => c.Equals("SegmentType", StringComparison.OrdinalIgnoreCase));

        if (timeIdx < 0 || stressIdx < 0)
            return points;

        int requiredLength = Math.Max(timeIdx, stressIdx);
        while (reader.ReadLine() is string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            string[] parts = line.Split(delimiter);
            if (parts.Length <= requiredLength)
                continue;

            if (!TryParseInvariant(parts[timeIdx], out double time) || !TryParseInvariant(parts[stressIdx], out double stress))
                continue;

            double strain = 0.0;
            if (strainIdx >= 0 && strainIdx < parts.Length)
                TryParseInvariant(parts[strainIdx], out strain);

            string segmentType = segmentIdx >= 0 && segmentIdx < parts.Length
                ? CleanCell(parts[segmentIdx])
                : "Simulation";
            points.Add(new ChartDataPoint(time, strain, stress, segmentType));
        }

        return points;
    }

    /// <summary>Parses OAAT sensitivity CSV rows using header names with positional fallback.</summary>
    /// <param name="csvContent">Raw sensitivity CSV text returned by the backend.</param>
    /// <returns>Parsed sensitivity points.</returns>
    public static List<SensitivityPoint> ParseSensitivityCsv(string csvContent)
    {
        List<SensitivityPoint> points = [];
        using StringReader reader = new(csvContent);
        string? header = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(header))
            return points;

        header = StripBom(header);
        char delimiter = header.Contains(';') ? ';' : ',';
        string[] columns = header.Split(delimiter);

        int varIdx = FindColumn(columns, static c => c.Contains("Variable", StringComparison.OrdinalIgnoreCase) || c.Contains("Value", StringComparison.OrdinalIgnoreCase));
        int initIdx = FindColumn(columns, static c => c.Contains("Initial", StringComparison.OrdinalIgnoreCase));
        int finalIdx = FindColumn(columns, static c => c.Contains("Final", StringComparison.OrdinalIgnoreCase));
        int pctIdx = FindColumn(columns, static c => c.Contains("Percentage", StringComparison.OrdinalIgnoreCase) || c.Contains('%'));

        if (varIdx < 0) varIdx = 0;
        if (initIdx < 0) initIdx = 1;
        if (finalIdx < 0) finalIdx = 2;
        if (pctIdx < 0) pctIdx = 4;

        int maxIdx = Math.Max(Math.Max(varIdx, initIdx), Math.Max(finalIdx, pctIdx));
        while (reader.ReadLine() is string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            string[] parts = line.Split(delimiter);
            if (parts.Length <= maxIdx)
                continue;

            if (TryParseInvariant(parts[varIdx], out double variableValue)
                && TryParseInvariant(parts[initIdx], out double initialStress)
                && TryParseInvariant(parts[finalIdx], out double finalStress)
                && TryParseInvariant(parts[pctIdx], out double percentageDelta))
            {
                points.Add(new SensitivityPoint(variableValue, initialStress, finalStress, percentageDelta));
            }
        }

        return points;
    }

    private static string StripBom(string value) =>
        value.Length > 0 && value[0] == '\uFEFF' ? value[1..] : value;

    private static string CleanCell(string raw) =>
        raw.Trim().Trim('"');

    private static int FindColumn(string[] columns, Func<string, bool> predicate) =>
        Array.FindIndex(columns, c => predicate(CleanCell(c)));

    private static bool TryParseInvariant(string raw, out double result) =>
        double.TryParse(CleanCell(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
}
