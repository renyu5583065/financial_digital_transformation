# 台股風險提醒與多空對比小看板

ASP.NET Core（.NET 10）Razor Pages 網站，由原本的 ASP.NET Web Forms（`Default.aspx`）改寫而成，可在 Linux／Docker 上執行，並部署到 [Render](https://render.com)。

## 專案結構

```
App_Data/            各股票的 risk_alerts_{代號}.csv 資料
Pages/Index.cshtml   主畫面（原 Default.aspx）
Pages/Index.cshtml.cs 頁面邏輯（原 Default.aspx.cs）
Services/            CSV 讀取與資料模型
wwwroot/css/site.css 樣式
Dockerfile           Render 部署用
render.yaml          Render Blueprint 設定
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
3. 部署完成後即可透過 Render 提供的網址瀏覽。

## 新增股票

1. 將 `risk_alerts_{代號}.csv` 放到 `App_Data/`（欄位：`Date,ActualClose,PredClose,PredRetPct,ActualRetPct,Vol20,RiskLevel`）。
2. 在 `Services/RiskDataService.cs` 的 `Stocks` 陣列加入代號與名稱。

> 本看板僅供風險觀察與學習參考，不構成投資建議。
