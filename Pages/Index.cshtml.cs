using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RiskDashboard.Services;

namespace RiskDashboard.Pages;

public class IndexModel : PageModel
{
    private readonly RiskDataService _data;

    public IndexModel(RiskDataService data) => _data = data;

    // ===== 表單參數（GET） =====
    [BindProperty(SupportsGet = true)] public string? Stock { get; set; }
    [BindProperty(SupportsGet = true)] public string? Date { get; set; }
    [BindProperty(SupportsGet = true)] public List<string> Cmp { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? CmpSet { get; set; }
    [BindProperty(SupportsGet = true)] public string? Pick { get; set; }

    // ===== 畫面輸出 =====
    public string StockCode { get; private set; } = "2330";
    public string StockLabel { get; private set; } = "2330 台積電";
    public string Msg { get; private set; } = "";
    public List<DailyAlertItem> Rows { get; private set; } = new();
    public string SelectedDate { get; private set; } = "-";
    public string MaxDateHint { get; private set; } = "";

    public string CloseVal { get; private set; } = "-";
    public string PredRetSub { get; private set; } = "-";
    public string VolRiskVal { get; private set; } = "-";
    public string AllocAdvice { get; private set; } = "-";
    public string CloseComment { get; private set; } = "-";

    public string BullScore { get; private set; } = "0 / 3 項";
    public string BearScore { get; private set; } = "0 / 3 項";
    public string BullChecksHtml { get; private set; } = "";
    public string BearChecksHtml { get; private set; } = "";
    public string NextStanceHtml { get; private set; } = "-";
    public string NextReason { get; private set; } = "-";
    public string VerifyHtml { get; private set; } = "-";

    public string CompareDate { get; private set; } = "-";
    public List<string> CheckedCodes { get; private set; } = new();
    public List<CompareRow> CompareRows { get; private set; } = new();

    public void OnGet()
    {
        // 「設為主看」按鈕
        string code = !string.IsNullOrEmpty(Pick) ? Pick : (Stock ?? "2330");
        if (!RiskDataService.IsKnownStock(code)) code = "2330";

        // 首次進入時預設勾選 2330、0050；之後以使用者勾選為準（可全不勾）
        CheckedCodes = string.IsNullOrEmpty(CmpSet)
            ? new List<string> { "2330", "0050" }
            : Cmp.Where(RiskDataService.IsKnownStock).Distinct().ToList();

        RefreshView(code, Date);
    }

    // ---------- 以下邏輯移植自原 Default.aspx.cs ----------

    public static string RenderLevelBadge(string level)
    {
        if (string.Equals(level, "High", StringComparison.OrdinalIgnoreCase))
            return "<span class='tag-high'>High</span>";
        if (string.Equals(level, "Medium", StringComparison.OrdinalIgnoreCase))
            return "<span class='tag-medium'>Medium</span>";
        return "<span class='tag-low'>Low</span>";
    }

    private static string GetAllocationRule(string riskLevel)
    {
        if (string.Equals(riskLevel, "High", StringComparison.OrdinalIgnoreCase))
            return "30% ～ 50%";
        if (string.Equals(riskLevel, "Medium", StringComparison.OrdinalIgnoreCase))
            return "60% ～ 80%";
        return "80% ～ 100%";
    }

    private static string BuildCloseComment(DailyAlertItem item, bool isFirstRow)
    {
        string volDesc = item.Vol20 >= 0.0200
            ? "近 20 日波動度偏高，盤中震盪較大"
            : (item.Vol20 >= 0.0120 ? "近 20 日波動度屬中等區間" : "近 20 日波動度相對平穩");

        if (isFirstRow)
            return string.Format("當日收盤價為 {0:F2}，為測試區間起始日；{1}。", item.ActualClose, volDesc);

        string dirDesc;
        if (item.DayChgPct > 1.0)
            dirDesc = string.Format("當日收盤價 {0:F2}，較前一交易日上漲 {1:F2}%，走勢明顯偏強", item.ActualClose, item.DayChgPct);
        else if (item.DayChgPct > 0.0)
            dirDesc = string.Format("當日收盤價 {0:F2}，較前一交易日小漲 {1:F2}%，收盤穩健", item.ActualClose, item.DayChgPct);
        else if (item.DayChgPct < -1.0)
            dirDesc = string.Format("當日收盤價 {0:F2}，較前一交易日下跌 {1:F2}%，回檔力道較明顯", item.ActualClose, Math.Abs(item.DayChgPct));
        else if (item.DayChgPct < 0.0)
            dirDesc = string.Format("當日收盤價 {0:F2}，較前一交易日小跌 {1:F2}%，呈溫和拉回", item.ActualClose, Math.Abs(item.DayChgPct));
        else
            dirDesc = string.Format("當日收盤價 {0:F2}，與前一交易日持平", item.ActualClose);

        return string.Format("{0}，且{1}。", dirDesc, volDesc);
    }

    private static string RenderCheckRow(bool isChecked, bool isBull, string labelText)
    {
        string css = isChecked ? (isBull ? "chk-item chk-on-bull" : "chk-item chk-on-bear") : "chk-item chk-off";
        string icon = isChecked ? "☑" : "☐";
        return string.Format("<div class='{0}'><span>{1}</span><span>{2}</span></div>", css, icon, labelText);
    }

    private void BuildBullBearComparison(List<DailyAlertItem> allRows, int idx)
    {
        DailyAlertItem item = allRows[idx];

        int startIdx = Math.Max(0, idx - 19);
        double sumClose = 0.0;
        int countClose = 0;
        for (int i = startIdx; i <= idx; i++)
        {
            sumClose += allRows[i].ActualClose;
            countClose++;
        }
        double ma20 = countClose > 0 ? sumClose / countClose : item.ActualClose;

        bool isHigh = string.Equals(item.RiskLevel, "High", StringComparison.OrdinalIgnoreCase);
        bool bullMa = item.ActualClose >= ma20;
        bool bullModel = item.PredRetPct >= 0.30;
        bool bullVol = item.Vol20 < 0.0250 && !isHigh;

        bool bearMa = item.ActualClose < ma20;
        bool bearModel = item.PredRetPct <= -0.30;
        bool bearVol = item.Vol20 >= 0.0300 || isHigh;

        int bullCount = (bullMa ? 1 : 0) + (bullModel ? 1 : 0) + (bullVol ? 1 : 0);
        int bearCount = (bearMa ? 1 : 0) + (bearModel ? 1 : 0) + (bearVol ? 1 : 0);

        BullScore = string.Format("{0} / 3 項符合", bullCount);
        BearScore = string.Format("{0} / 3 項符合", bearCount);

        var sbBull = new StringBuilder();
        sbBull.Append(RenderCheckRow(bullMa, true, string.Format("收盤站上 20 日均線（MA20：{0:F2}）", ma20)));
        sbBull.Append(RenderCheckRow(bullModel, true, string.Format("模型預測隔日報酬 ≥ +0.30%（目前：{0:+0.000;-0.000;0.000}%）", item.PredRetPct)));
        sbBull.Append(RenderCheckRow(bullVol, true, string.Format("波動度平穩且非高風險（Vol20：{0:F4}）", item.Vol20)));
        BullChecksHtml = sbBull.ToString();

        var sbBear = new StringBuilder();
        sbBear.Append(RenderCheckRow(bearMa, false, string.Format("收盤跌破 20 日均線（MA20：{0:F2}）", ma20)));
        sbBear.Append(RenderCheckRow(bearModel, false, string.Format("模型預測隔日報酬 ≤ -0.30%（目前：{0:+0.000;-0.000;0.000}%）", item.PredRetPct)));
        sbBear.Append(RenderCheckRow(bearVol, false, string.Format("波動度偏高或風險等級為 High（{0}）", System.Net.WebUtility.HtmlEncode(item.RiskLevel))));
        BearChecksHtml = sbBear.ToString();

        string ratioLabel = GetAllocationRule(item.RiskLevel);

        if (bullCount >= bearCount + 1)
        {
            NextStanceHtml = "<span class='stance-bull'>偏向「看多」</span>";
            NextReason = string.Format("多方勾選 {0} 項、空方勾選 {1} 項，整體技術面與模型條件較有利偏多觀察（建議水位 {2}，隔日預估收盤 {3:F2}）；仍需留意未勾選條件或盤中突發波動。", bullCount, bearCount, ratioLabel, item.PredClose);
        }
        else if (bearCount >= bullCount + 1)
        {
            NextStanceHtml = "<span class='stance-bear'>偏向「看空／保守」</span>";
            NextReason = string.Format("空方勾選 {0} 項、多方勾選 {1} 項，下檔或震盪壓力較重（隔日預估收盤 {2:F2}），接下來宜保守看待並將水位控制在 {3}。", bearCount, bullCount, item.PredClose, ratioLabel);
        }
        else
        {
            NextStanceHtml = "<span class='stance-neutral'>「多空拉鋸／中性觀望」</span>";
            NextReason = string.Format("多方 {0} 項與空方 {1} 項力道接近，代表均線位置、模型預測與波動度訊號出現分歧，建議先中性觀望（參考水位 {2}），等隔日走勢確認後再做決定。", bullCount, bearCount, ratioLabel);
        }
    }

    private static string BuildVerifyHtml(DailyAlertItem item, bool isLastRow)
    {
        if (isLastRow)
            return "<span class='verify-wait'>待下個交易日開盤驗證</span> 此日為資料最後一個收盤日，尚未有隔日實際收盤紀錄。";

        bool sameDir = (item.PredRetPct >= 0 && item.ActualRetPct >= 0) ||
                       (item.PredRetPct < 0 && item.ActualRetPct < 0);
        double absErr = Math.Abs(item.ActualRetPct - item.PredRetPct);

        if (sameDir && absErr < 1.5)
            return string.Format("<span class='verify-ok'>方向命中・誤差小</span> 當時預測隔日 {0:+0.000;-0.000;0.000}%，隔日實際報酬為 {1:+0.000;-0.000;0.000}%（誤差 {2:F2}%），預警方向與實際走勢一致。", item.PredRetPct, item.ActualRetPct, absErr);
        if (sameDir)
            return string.Format("<span class='verify-ok'>方向命中・波動放大</span> 當時預測隔日 {0:+0.000;-0.000;0.000}%，隔日實際報酬為 {1:+0.000;-0.000;0.000}%（誤差 {2:F2}%），方向抓對但實際起伏比模型預估更大。", item.PredRetPct, item.ActualRetPct, absErr);
        return string.Format("<span class='verify-miss'>方向失準・需人工覆核</span> 當時預測隔日 {0:+0.000;-0.000;0.000}%，但隔日實際報酬為 {1:+0.000;-0.000;0.000}%（誤差 {2:F2}%），顯示單靠歷史價量仍會受突發消息或轉折影響。", item.PredRetPct, item.ActualRetPct, absErr);
    }

    private void BindCompareTable(string targetDate)
    {
        CompareDate = targetDate;
        CompareRows = new List<CompareRow>();

        foreach (string code in CheckedCodes)
        {
            List<DailyAlertItem> sRows = _data.LoadRows(code);
            if (sRows.Count == 0) continue;

            DailyAlertItem matched = sRows.FirstOrDefault(r => r.Date == targetDate) ?? sRows[^1];

            string hint;
            if (string.Equals(matched.RiskLevel, "High", StringComparison.OrdinalIgnoreCase))
                hint = matched.PredRetPct < -0.30 ? "高風險＋偏空，宜減碼" : "波動偏高，嚴控水位";
            else if (matched.PredRetPct >= 0.30)
                hint = "短線偏多觀察";
            else if (matched.PredRetPct <= -0.30)
                hint = "短線偏空保守";
            else
                hint = "走勢平穩，中性觀察";

            CompareRows.Add(new CompareRow
            {
                StockCode = code,
                StockLabel = RiskDataService.GetStockName(code),
                ActualClose = matched.ActualClose,
                PredRetPct = matched.PredRetPct,
                Vol20 = matched.Vol20,
                RiskLevel = matched.RiskLevel,
                AllocText = GetAllocationRule(matched.RiskLevel),
                ShortHint = hint
            });
        }
    }

    private void RefreshView(string stockCode, string? preferredDate)
    {
        StockCode = stockCode;
        StockLabel = RiskDataService.GetStockName(stockCode);

        Rows = _data.LoadRows(stockCode);
        if (Rows.Count == 0)
        {
            Msg = "找不到 App_Data/risk_alerts_" + stockCode + ".csv，請先放入 CSV。";
            return;
        }

        string lastDate = Rows[^1].Date;
        MaxDateHint = "（資料上限：最後收盤日 " + lastDate + "）";

        int chosenIdx = Rows.Count - 1;
        if (!string.IsNullOrEmpty(preferredDate))
        {
            int found = Rows.FindIndex(r => r.Date == preferredDate);
            if (found >= 0) chosenIdx = found;
        }

        DailyAlertItem current = Rows[chosenIdx];
        SelectedDate = current.Date;

        CloseVal = string.Format("{0:F2} → {1:F2}", current.ActualClose, current.PredClose);
        PredRetSub = string.Format("預測隔日報酬：{0:+0.000;-0.000;0.000}%", current.PredRetPct);
        VolRiskVal = string.Format("{0:F4} / {1}", current.Vol20, current.RiskLevel);
        AllocAdvice = GetAllocationRule(current.RiskLevel);
        CloseComment = BuildCloseComment(current, chosenIdx == 0);

        BuildBullBearComparison(Rows, chosenIdx);
        VerifyHtml = BuildVerifyHtml(current, chosenIdx == Rows.Count - 1);
        BindCompareTable(current.Date);
    }
}
