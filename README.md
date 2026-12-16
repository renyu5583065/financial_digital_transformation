# 台股風險提醒與多空決策看板

結合機器學習預測與波動監控的台股輔助看板：先看風險燈號與多空結論，再決定投入比例。

- 線上網址：https://financial-digital-transformation.onrender.com/
- 技術：ASP.NET Core（.NET 10）Razor Pages ＋ Python（scikit-learn），以 Docker 部署到 [Render](https://render.com)
- 標的：2330 台積電、0050 元大台灣50、2327 國巨、2303 聯電

## 風險燈號判定

每個交易日收盤後，只用**當天收盤前已經知道的資訊**判定風險等級。由上往下檢查，符合任一條件就停在該等級：

| 燈號 | 判定條件（任一成立即可） | 參考投入資金比例 |
|---|---|---|
| **高風險** High | ① 模型預估明日**跌幅超過 1.5%**<br>② 20 日波動度（Vol20）高於**過去一年（250 個交易日）的第 80 百分位** | 30% ～ 50% |
| **中風險** Medium | ① 模型預估明日**下跌**（跌幅未達 1.5%）<br>② 模型**近 20 個交易日的平均預測誤差**高於歷史第 80 百分位 | 60% ～ 80% |
| **低風險** Low | 以上條件都不符合 | 80% ～ 100% |

### 名詞說明

- **Vol20**：近 20 個交易日日報酬率的標準差。數字越大，代表每天漲跌幅度越大。
- **預測誤差**：模型預估報酬與實際報酬的差距（取絕對值）。某天的誤差要等隔天收盤才知道，所以第 t 天只會用到第 t−1 天以前的誤差。

### 設計原則

- **不使用未來資料**：兩個門檻都是「截至當天」的滾動百分位，波動門檻每天以過去一年的資料重新計算，會隨市場整體波動水準調整，避免事後諸葛（look-ahead bias）。
- **特別警示**：若燈號為高風險、但模型預估上漲（≥ +0.3%），結論一律顯示「高風險警戒・切勿重倉追價」。
- **燈號與多空檢核**：低風險讓多方條件加一分，高風險讓空方條件加一分，中風險兩邊都不加分。多空檢核的另外兩項是「收盤是否站上 20 日均線」與「模型預估明日漲跌是否超過 ±0.3%」。

### 預測模型

- 隨機森林（`RandomForestRegressor`，100 棵樹）
- 輸入：過去 20 個交易日的價量特徵，包括日報酬、高低價差、開收盤變化、5／20 日均線乖離、Vol20、成交量變化、RSI(14)
- 輸出：下一個交易日的報酬率 (%)
- 資料切分：前 70% 訓練、接著 15% 驗證（計算誤差門檻）、最後 15% 為網站顯示的測試期
- 股價資料來源：Yahoo Finance（`yfinance`，還原權息）

判定邏輯的實作在 [`tools/generate_risk_alerts.py`](tools/generate_risk_alerts.py)，網站上對應的說明在首頁的「風險燈號怎麼判定？」區塊。

## 資料格式

`App_Data/risk_alerts_{代號}.csv` 的每一列代表「第 t 個交易日收盤後」能看到的資訊：

| 欄位 | 說明 |
|---|---|
| `Date` | 第 t 日 |
| `ActualClose` | 第 t 日收盤價 |
| `PredClose` | 模型預測的第 t+1 日（明日）收盤價 |
| `PredRetPct` | 模型預測的明日報酬 (%) |
| `ActualRetPct` | 明日實際報酬 (%)；最後一列尚未發生，留空 |
| `Vol20` | 截至第 t 日的 20 日報酬標準差 |
| `RiskLevel` | `High` / `Medium` / `Low` |

## 更新資料

### 每日自動更新

[`.github/workflows/update-data.yml`](.github/workflows/update-data.yml) 會在**台灣時間週一至週五 16:00**（台股收盤後）自動執行，19:00 再跑一次作為備援：

1. 從 Yahoo Finance 下載最新股價、重新訓練模型並產生 CSV。
2. 有新交易日才 commit 到 `main`；休市日不會產生 commit。
3. push 後 Render 自動重新部署，網站就會顯示最新資料。

也可以到 GitHub repo 的 **Actions → 每日更新風險資料 → Run workflow** 手動執行。若四檔股票全部下載失敗，該次執行會顯示失敗，GitHub 會寄信通知。

> GitHub 的排程可能延遲數分鐘到一小時。若 repo 連續 60 天沒有任何活動，GitHub 會自動停用排程，需到 Actions 頁面重新啟用。

### 手動更新

在專案根目錄執行：

```bash
pip install -r tools/requirements.txt
python tools/generate_risk_alerts.py           # 有新交易日才覆寫 CSV
python tools/generate_risk_alerts.py --force   # 強制全部重算（例如修改判定規則後）
```

完成後 commit 並 push，Render 會自動重新部署。

> 模型每天會用最新資料重新訓練，加上 Yahoo 的還原權息股價有極小的浮點誤差，因此每次更新時，過去日期的預測值與燈號也可能微幅變動。

## 專案結構

```
App_Data/                   各股票的 risk_alerts_{代號}.csv
Pages/Index.cshtml          主畫面
Pages/Index.cshtml.cs       頁面邏輯（多空判斷、評論、驗證、比較表）
Services/RiskDataService.cs CSV 讀取與資料模型
tools/                      產生 CSV 的 Python 程式
.github/workflows/          每日自動更新資料的 GitHub Actions
wwwroot/css/site.css        樣式
wwwroot/js/chart-init.js    走勢與風險區間圖（Chart.js）
Dockerfile                  Render 部署用
render.yaml                 Render Blueprint 設定
```

## 本機執行

需安裝 [.NET 10 SDK](https://dotnet.microsoft.com/download)：

```bash
dotnet run
```

或使用 Docker：

```bash
docker build -t risk-dashboard .
docker run -p 8080:8080 risk-dashboard
```

然後開啟 http://localhost:8080

## 部署到 Render

1. 將此專案推到 GitHub。
2. 在 Render 選 **New → Blueprint**，選擇此 repo（會讀取 `render.yaml`）；
   或選 **New → Web Service**，Runtime 選 **Docker**，其餘用預設即可。
3. 之後每次 push 到 `main`，Render 都會自動重新部署。

## 新增股票

1. 在 `tools/generate_risk_alerts.py` 的 `tickers` 加入代號，執行後會產生 `App_Data/risk_alerts_{代號}.csv`。
2. 在 `Services/RiskDataService.cs` 的 `Stocks` 陣列加入代號與名稱。

> 本看板僅提供歷史價量統計與模型風險評估資訊，供風險觀察與學習參考，不構成任何投資建議。
