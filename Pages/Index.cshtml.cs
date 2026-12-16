using System.Text;
using System.Text.Json;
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
    [BindProperty(SupportsGet = true)] public string? Nav { get; set; }

    // ===== 畫面輸出 =====
    public string StockCode { get; private set; } = "2330";
    public string StockLabel { get; private set; } = "2330 台積電";
    public string Msg { get; private set; } = "";
    public List<DailyAlertItem> Rows { get; private set; } = new();
    public string SelectedDate { get; private set; } = "-";
    public bool CanPrev { get; private set; }
    public bool CanNext { get; private set; }

    public string HeroStanceHtml { get; private set; } = "";
    public string HeroReason { get; private set; } = "-";
    public string CloseComment { get; private set; } = "-";
    public string HeroRiskBadgeHtml { get; private set; } = "";
    public string HeroAlloc { get; private set; } = "-";
    public string CurrentRiskLevel { get; private set; } = "";
    public string RecentHitRate { get; private set; } = "-";

    public string CloseVal { get; private set; } = "-";
    public string PredRetSub { get; private set; } = "-";
    public string VolPlainVal { get; private set; } = "-";
    public string VolRawSub { get; private set; } = "-";
    public string MaStatusVal { get; private set; } = "-";
    public string MaSub { get; private set; } = "-";

    public string ChartDate { get; private set; } = "-";
    public string ChartJson { get; private set; } = "";

    public string BullScore { get; private set; } = "0 / 3 項";
    public string BearScore { get; private set; } = "0 / 3 項";
    public string BullChecksHtml { get; private set; } = "";
    public string BearChecksHtml { get; private set; } = "";
    public string VerifyHtml { get; private set; } = "";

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

        RefreshView(code, Date, Nav);
    }

    // ---------- 以下邏輯移植自原 Default.aspx.cs ----------

    public static string FormatDirectionRet(double pct)
    {
        if (pct >= 0.30) return Fmt.F("看漲 +{0:F1}%", pct);
        if (pct <= -0.30) return Fmt.F("看跌 {0:F1}%", pct);
        return Fmt.F("持平 ({0:+0.0;-0.0;0.0}%)", pct);
    }

    public static string RenderRiskBadge(string level)
    {
        if (string.Equals(level, "High", StringComparison.OrdinalIgnoreCase))
            return "<span class='risk-high'>高風險</span>";
        if (string.Equals(level, "Medium", StringComparison.OrdinalIgnoreCase))
            return "<span class='risk-medium'>中風險</span>";
        if (string.Equals(level, "Low", StringComparison.OrdinalIgnoreCase))
            return "<span class='risk-low'>低風險</span>";
        return "<span class='risk-low'>無資料</span>";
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
        bool isHigh = string.Equals(item.RiskLevel, "High", StringComparison.OrdinalIgnoreCase);
        bool isMed = string.Equals(item.RiskLevel, "Medium", StringComparison.OrdinalIgnoreCase);
        string riskDesc = isHigh ? "目前處於高風險波動區" : (isMed ? "目前處於中度波動區" : "目前波動相對溫和");

        if (isFirstRow)
            return Fmt.F("收盤 {0:F2}（區間起始日），{1}。", item.ActualClose, riskDesc);

        string dirDesc;
        if (item.DayChgPct > 1.0)
            dirDesc = Fmt.F("較前日上漲 {0:F1}%（走勢偏強）", item.DayChgPct);
        else if (item.DayChgPct > 0.0)
            dirDesc = Fmt.F("較前日小漲 {0:F1}%", item.DayChgPct);
        else if (item.DayChgPct < -1.0)
            dirDesc = Fmt.F("較前日下跌 {0:F1}%（回檔明顯）", Math.Abs(item.DayChgPct));
        else if (item.DayChgPct < 0.0)
            dirDesc = Fmt.F("較前日小跌 {0:F1}%", Math.Abs(item.DayChgPct));
        else
            dirDesc = "與前日持平";

        return Fmt.F("{0}，且{1}。", dirDesc, riskDesc);
    }

    private static string RenderCheckRow(bool isChecked, bool isBull, string labelText)
    {
        string css = isChecked ? (isBull ? "chk-item chk-on-bull" : "chk-item chk-on-bear") : "chk-item chk-off";
        string icon = isChecked ? "☑" : "☐";
        return Fmt.F("<div class='{0}'><span>{1}</span><span>{2}</span></div>", css, icon, labelText);
    }

    private void BuildHeroAndChecklist(List<DailyAlertItem> allRows, int idx)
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

        bool isHighRisk = string.Equals(item.RiskLevel, "High", StringComparison.OrdinalIgnoreCase);
        bool isLowRisk = string.Equals(item.RiskLevel, "Low", StringComparison.OrdinalIgnoreCase);

        bool bullMa = item.ActualClose >= ma20;  // 多方①：收盤站上月線
        bool bullModel = item.PredRetPct >= 0.30;  // 多方②：預估漲幅 ≥ 0.3%
        bool bullRisk = isLowRisk;  // 多方③：風險燈號為低

        bool bearMa = item.ActualClose < ma20;  // 空方①：收盤跌破月線
        bool bearModel = item.PredRetPct <= -0.30;  // 空方②：預估跌幅 ≥ 0.3%
        bool bearRisk = isHighRisk;  // 空方③：風險燈號為高

        int bullCount = (bullMa ? 1 : 0) + (bullModel ? 1 : 0) + (bullRisk ? 1 : 0);  // 多方符合幾項
        int bearCount = (bearMa ? 1 : 0) + (bearModel ? 1 : 0) + (bearRisk ? 1 : 0);  // 空方符合幾項

        BullScore = Fmt.F("{0} / 3 項", bullCount);
        BearScore = Fmt.F("{0} / 3 項", bearCount);

        var sbBull = new StringBuilder();
        sbBull.Append(RenderCheckRow(bullMa, true, Fmt.F("收盤站上 20 日均線（月線 {0:F1}）", ma20)));
        sbBull.Append(RenderCheckRow(bullModel, true, Fmt.F("模型預估明日上漲（{0:+0.0;-0.0;0.0}%）", item.PredRetPct)));
        sbBull.Append(RenderCheckRow(bullRisk, true, "風險燈號為低風險（波動溫和）"));
        BullChecksHtml = sbBull.ToString();

        var sbBear = new StringBuilder();
        sbBear.Append(RenderCheckRow(bearMa, false, Fmt.F("收盤跌破 20 日均線（月線 {0:F1}）", ma20)));
        sbBear.Append(RenderCheckRow(bearModel, false, Fmt.F("模型預估明日下跌（{0:+0.0;-0.0;0.0}%）", item.PredRetPct)));
        sbBear.Append(RenderCheckRow(bearRisk, false, "風險燈號亮起高風險（波動劇烈）"));
        BearChecksHtml = sbBear.ToString();

        HeroRiskBadgeHtml = RenderRiskBadge(item.RiskLevel);
        HeroAlloc = GetAllocationRule(item.RiskLevel);

        string maDesc = bullMa ? "均線站穩偏多" : "均線跌破偏弱";
        string modelDesc = bullModel ? "模型預估上漲" : (bearModel ? "模型預估下跌" : "模型預估持平");

        if (isHighRisk && bullModel)
        {
            HeroStanceHtml = "<span class='dir-neutral'>高風險警戒・切勿重倉追價</span>";
            HeroReason = Fmt.F("雖然{0}，但目前處於高風險劇烈波動區（每日平均晃動 ±{1:F1}%），建議將投入比例控制在 {2}。", modelDesc, item.Vol20 * 100.0, GetAllocationRule(item.RiskLevel));
        }
        else if (bullCount >= bearCount + 1)
        {
            HeroStanceHtml = "<span class='dir-bull'>偏向看多・可分批觀察</span>";
            HeroReason = Fmt.F("{0}且{1}，多方條件佔優勢（符合 {2} 項），可依風險等級參考投入 {3}。", maDesc, modelDesc, bullCount, GetAllocationRule(item.RiskLevel));
        }
        else if (bearCount >= bullCount + 1)
        {
            HeroStanceHtml = "<span class='dir-bear'>偏向看空・建議保守減碼</span>";
            HeroReason = Fmt.F("{0}且{1}，空方壓力較重（符合 {2} 項），建議保守控管部位在 {3}。", maDesc, modelDesc, bearCount, GetAllocationRule(item.RiskLevel));
        }
        else
        {
            HeroStanceHtml = "<span class='dir-neutral'>多空拉鋸・建議中性觀望</span>";
            HeroReason = Fmt.F("{0}，但{1}，多空訊號不一致，建議先觀望並將資金維持在 {2}。", maDesc, modelDesc, GetAllocationRule(item.RiskLevel));
        }

        MaStatusVal = bullMa ? "站上月線（偏強）" : "跌破月線（偏弱）";
        MaSub = Fmt.F("收盤 {0:F1} ／ 20 日均價 {1:F1}", item.ActualClose, ma20);

        int evalEnd = idx - 1;
        int evalStart = Math.Max(0, evalEnd - 19);
        int evalTotal = 0;
        int evalHits = 0;
        for (int i = evalStart; i <= evalEnd; i++)
        {
            if (!allRows[i].ActualRetPct.HasValue) continue;
            double act = allRows[i].ActualRetPct!.Value;
            bool hit = (allRows[i].PredRetPct >= 0 && act >= 0) ||
                       (allRows[i].PredRetPct < 0 && act < 0);
            evalTotal++;
            if (hit) evalHits++;
        }

        if (evalTotal > 0)
        {
            double pct = (double)evalHits / evalTotal * 100.0;
            RecentHitRate = Fmt.F("此模型近 {0} 個交易日方向命中 {1}/{0}（{2:F0}%）", evalTotal, evalHits, pct);
        }
        else
        {
            RecentHitRate = "區間首日，尚無前期命中統計";
        }
    }

    private static string BuildVerifyHtml(DailyAlertItem item, bool isLastRow)
    {
        if (isLastRow || !item.ActualRetPct.HasValue)
            return "<strong>待下個交易日開盤驗證</strong>（此日為資料最後一個收盤日，尚未有隔日實際結果）。";

        double actual = item.ActualRetPct.Value;
        bool sameDir = (item.PredRetPct >= 0 && actual >= 0) ||
                       (item.PredRetPct < 0 && actual < 0);

        if (sameDir)
            return Fmt.F("<span class='dir-bull'>✓ 方向命中</span> 當時模型預估 {0:+0.0;-0.0;0.0}%，隔日實際漲跌 {1:+0.0;-0.0;0.0}%，方向一致。", item.PredRetPct, actual);
        return Fmt.F("<span class='dir-bear'>✗ 方向失準（需人工覆核）</span> 當時模型預估 {0:+0.0;-0.0;0.0}%，但隔日實際漲跌 {1:+0.0;-0.0;0.0}%，顯示突發消息或轉折仍需搭配風險燈號控管。", item.PredRetPct, actual);
    }

    private void BindChartData(List<DailyAlertItem> rows, int chosenIdx)
    {
        int startIdx = Math.Max(0, chosenIdx - 59);
        var labels = new List<string>();
        var closes = new List<double>();
        var risks = new List<string>();
        int selectedChartIdx = 0;

        for (int i = startIdx; i <= chosenIdx; i++)
        {
            if (i == chosenIdx) selectedChartIdx = labels.Count;
            labels.Add(rows[i].Date);
            closes.Add(rows[i].ActualClose);
            risks.Add(rows[i].RiskLevel);
        }

        ChartDate = rows[chosenIdx].Date;
        ChartJson = JsonSerializer.Serialize(new { labels, closes, risks, selectedIndex = selectedChartIdx });
    }

    private void BindCompareTable(string targetDate)
    {
        CompareDate = targetDate;
        CompareRows = new List<CompareRow>();

        foreach (string code in CheckedCodes)
        {
            List<DailyAlertItem> sRows = _data.LoadRows(code);
            DailyAlertItem? matched = sRows.FirstOrDefault(r => r.Date == targetDate);

            if (matched == null)
            {
                CompareRows.Add(new CompareRow
                {
                    StockCode = code,
                    StockLabel = RiskDataService.GetStockName(code),
                    HasData = false,
                    CloseDisplay = "無當日資料",
                    PredDisplay = "-",
                    VolDisplay = "-",
                    RiskLevel = "None",
                    AllocText = "-",
                    ShortHint = "此檔該日無交易紀錄"
                });
                continue;
            }

            string hint;
            if (string.Equals(matched.RiskLevel, "High", StringComparison.OrdinalIgnoreCase))
                hint = matched.PredRetPct < -0.30 ? "高風險且看跌，宜減碼" : "高風險震盪，嚴控比例";
            else if (matched.PredRetPct >= 0.30)
                hint = "波動可控，模型看漲";
            else if (matched.PredRetPct <= -0.30)
                hint = "模型看跌，宜保守";
            else
                hint = "波動平穩，中性觀察";

            CompareRows.Add(new CompareRow
            {
                StockCode = code,
                StockLabel = RiskDataService.GetStockName(code),
                HasData = true,
                CloseDisplay = Fmt.F("{0:F2}", matched.ActualClose),
                PredDisplay = FormatDirectionRet(matched.PredRetPct),
                VolDisplay = Fmt.F("±{0:F1}%", matched.Vol20 * 100.0),
                RiskLevel = matched.RiskLevel,
                AllocText = GetAllocationRule(matched.RiskLevel),
                ShortHint = hint
            });
        }
    }

    private void RefreshView(string stockCode, string? preferredDate, string? nav)
    {
        StockCode = stockCode;
        StockLabel = RiskDataService.GetStockName(stockCode);

        Rows = _data.LoadRows(stockCode);
        if (Rows.Count == 0)
        {
            Msg = "找不到 App_Data/risk_alerts_" + stockCode + ".csv，請先確認資料檔案。";
            return;
        }

        int chosenIdx = Rows.Count - 1;
        if (!string.IsNullOrEmpty(preferredDate))
        {
            int found = Rows.FindIndex(r => r.Date == preferredDate);
            if (found >= 0) chosenIdx = found;
        }

        // 「← 前日」「次日 →」
        if (nav == "prev" && chosenIdx > 0) chosenIdx--;
        else if (nav == "next" && chosenIdx < Rows.Count - 1) chosenIdx++;

        CanPrev = chosenIdx > 0;
        CanNext = chosenIdx < Rows.Count - 1;

        DailyAlertItem current = Rows[chosenIdx];
        SelectedDate = current.Date;
        CurrentRiskLevel = current.RiskLevel switch
        {
            var l when l.Equals("High", StringComparison.OrdinalIgnoreCase) => "High",
            var l when l.Equals("Medium", StringComparison.OrdinalIgnoreCase) => "Medium",
            var l when l.Equals("Low", StringComparison.OrdinalIgnoreCase) => "Low",
            _ => ""
        };

        CloseVal = Fmt.F("收盤 {0:F1}", current.ActualClose);
        PredRetSub = Fmt.F("模型預估明日：{0}（目標價 {1:F1}）", FormatDirectionRet(current.PredRetPct), current.PredClose);

        string riskZh = string.Equals(current.RiskLevel, "High", StringComparison.OrdinalIgnoreCase) ? "高風險" :
                       (string.Equals(current.RiskLevel, "Medium", StringComparison.OrdinalIgnoreCase) ? "中風險" : "低風險");
        VolPlainVal = Fmt.F("每日平均晃動 ±{0:F1}%", current.Vol20 * 100.0);
        VolRawSub = Fmt.F("風險等級：{0}（Vol20 = {1:F4}）", riskZh, current.Vol20);

        CloseComment = BuildCloseComment(current, chosenIdx == 0);
        BuildHeroAndChecklist(Rows, chosenIdx);
        VerifyHtml = BuildVerifyHtml(current, chosenIdx == Rows.Count - 1);

        BindChartData(Rows, chosenIdx);
        BindCompareTable(current.Date);
    }
}
