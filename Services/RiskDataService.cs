using System.Globalization;

namespace RiskDashboard.Services;

public class DailyAlertItem
{
    public string Date { get; set; } = "";
    public double ActualClose { get; set; }
    public double PredClose { get; set; }
    public double PredRetPct { get; set; }
    /// <summary>明日實際報酬；最後一個交易日尚未揭曉時為 null。</summary>
    public double? ActualRetPct { get; set; }
    public double Vol20 { get; set; }
    public string RiskLevel { get; set; } = "";
    public double DayChgPct { get; set; }

    public string PredRetDisplay => RiskDashboard.Pages.IndexModel.FormatDirectionRet(PredRetPct);
    public string ActualRetDisplay => ActualRetPct.HasValue
        ? RiskDashboard.Pages.IndexModel.FormatDirectionRet(ActualRetPct.Value)
        : "待驗證";
    public string VolPctDisplay => Fmt.F("±{0:F1}%", Vol20 * 100.0);
}

public class CompareRow
{
    public string StockCode { get; set; } = "";
    public string StockLabel { get; set; } = "";
    public bool HasData { get; set; }
    public string CloseDisplay { get; set; } = "";
    public string PredDisplay { get; set; } = "";
    public string VolDisplay { get; set; } = "";
    public string RiskLevel { get; set; } = "";
    public string AllocText { get; set; } = "";
    public string ShortHint { get; set; } = "";
}

/// <summary>讀取 App_Data 下的 risk_alerts_{code}.csv。</summary>
public class RiskDataService
{
    public static readonly (string Code, string Label)[] Stocks =
    {
        ("2330", "2330 台積電"),
        ("0050", "0050 元大台灣50"),
        ("2327", "2327 國巨"),
        ("2303", "2303 聯電"),
    };

    private readonly string _dataDir;

    public RiskDataService(IWebHostEnvironment env)
    {
        _dataDir = Path.Combine(env.ContentRootPath, "App_Data");
    }

    public static bool IsKnownStock(string? code) => Stocks.Any(s => s.Code == code);

    public static string GetStockName(string code)
    {
        foreach (var s in Stocks)
            if (s.Code == code) return s.Label;
        return code;
    }

    private static double ParseSafeDouble(string raw)
    {
        return double.TryParse(raw.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var val) ? val : 0.0;
    }

    public List<DailyAlertItem> LoadRows(string stockCode)
    {
        var rows = new List<DailyAlertItem>();
        if (!IsKnownStock(stockCode)) return rows; // 避免路徑注入

        string path = Path.Combine(_dataDir, "risk_alerts_" + stockCode + ".csv");
        if (!File.Exists(path)) return rows;

        string[] lines = File.ReadAllLines(path);
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            string[] c = line.Split(',');
            if (c.Length < 7) continue;

            double actualClose = ParseSafeDouble(c[1]);
            double dayChgPct = 0.0;
            if (rows.Count > 0 && rows[^1].ActualClose > 0)
            {
                double prevClose = rows[^1].ActualClose;
                dayChgPct = (actualClose - prevClose) / prevClose * 100.0;
            }

            rows.Add(new DailyAlertItem
            {
                Date = c[0].Trim(),
                ActualClose = actualClose,
                PredClose = ParseSafeDouble(c[2]),
                PredRetPct = ParseSafeDouble(c[3]),
                ActualRetPct = string.IsNullOrWhiteSpace(c[4]) ? null : ParseSafeDouble(c[4]),
                Vol20 = ParseSafeDouble(c[5]),
                RiskLevel = c[6].Trim(),
                DayChgPct = dayChgPct
            });
        }

        return rows;
    }
}

/// <summary>
/// 數字格式化：先把 double 轉成 decimal（取 15 位有效數字）再格式化，
/// 讓四捨五入結果與原本 .NET Framework 版本一致（例如 3.55 → 3.6）。
/// </summary>
public static class Fmt
{
    private static object Conv(object? a) =>
        a is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) < 7.9e27 ? (decimal)d : a!;

    public static string F(string format, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, format, args.Select(Conv).ToArray());

    public static string N(double value, string format) => F("{0:" + format + "}", value);
}
