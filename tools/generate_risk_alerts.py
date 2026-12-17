"""
產生網站使用的 App_Data/risk_alerts_{代號}.csv。

每一列代表「第 t 個交易日收盤後」能看到的資訊：
  Date          第 t 日
  ActualClose   第 t 日收盤價
  PredClose     模型預測的第 t+1 日（明日）收盤價
  PredRetPct    模型預測的明日報酬 (%)
  ActualRetPct  明日實際報酬 (%)；最後一列尚未發生，留空
  Vol20         截至第 t 日的 20 日報酬標準差
  RiskLevel     只用第 t 日收盤前已知的資訊判定的風險等級

風險等級（由上往下判斷）：
  High   ：預測明日報酬 < -1.5%，或 Vol20 ≥ 過去一年（250 個交易日）Vol20 的第 80 百分位
  Medium ：預測明日報酬 < 0，或「近 20 日模型平均誤差」≥ 過去同一指標的第 80 百分位
  Low    ：其他

與舊版差異：
  1. 舊版 Medium 用「當日實際誤差」判斷，需要先知道實際結果（前視偏誤）；
     舊版門檻則是用整段測試期（含未來）算百分位。
     改成只用已經揭曉的過去誤差，門檻也改為「截至當日」的滾動百分位。
  2. 舊版每一列的預測對象是「本列日期」，網站卻顯示為「明日」。
     改成每一列都預測下一個交易日，並多輸出最後一天對下個交易日的預測。

執行（於專案根目錄）：
  pip install -r tools/requirements.txt
  python tools/generate_risk_alerts.py           # 只有出現新交易日才覆寫 CSV
  python tools/generate_risk_alerts.py --force   # 強制全部重算（例如修改判定規則後）
"""
import os
import sys
import time

import numpy as np
import pandas as pd
import yfinance as yf
from sklearn.ensemble import RandomForestRegressor
from sklearn.preprocessing import StandardScaler

tickers = {
    "2330": "2330.TW",
    "0050": "0050.TW",
    "2327": "2327.TW",
    "2303": "2303.TW",
}
window = 20
err_window = 20
pct = 80
vol_lookback = 250  # 波動門檻回看約一年
out_dir = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "App_Data")
os.makedirs(out_dir, exist_ok=True)

features = ["ret", "hl_range", "oc_change", "ma5_gap", "ma20_gap", "vol20", "log_volume_chg", "rsi14"]



def download(sym, tries=3):
    """下載股價，失敗時重試；仍失敗回傳 None（保留原本的 CSV）。"""
    for attempt in range(1, tries + 1):
        try:
            hist = yf.download(sym, period="3y", auto_adjust=True, progress=False)
            if hist is not None and not hist.empty:
                return hist
            print(f"  {sym} 第 {attempt} 次下載沒有資料")
        except Exception as ex:  # 網路或 Yahoo 端暫時錯誤
            print(f"  {sym} 第 {attempt} 次下載失敗：{ex}")
        time.sleep(10 * attempt)
    return None


def last_date_in(path):
    """讀取現有 CSV 的最後日期（YYYY/MM/DD），沒有檔案則回傳空字串。"""
    try:
        return pd.read_csv(path)["Date"].iloc[-1]
    except Exception:
        return ""


force = "--force" in sys.argv
failed = []
updated = []
for code, yf_sym in tickers.items():
    hist = download(yf_sym)
    if hist is None:
        print(f"抓不到 {yf_sym} 資料，保留原本的 CSV")
        failed.append(code)
        continue
    if isinstance(hist.columns, pd.MultiIndex):
        hist.columns = hist.columns.get_level_values(0)

    c = hist["Close"]  # 收盤價
    df = pd.DataFrame({  # 建立 8 個價量特徵
        "date": hist.index,  # 交易日期
        "close": c.values,  # 收盤價
        "ret": c.pct_change().values,  # ① 日報酬率
        "hl_range": ((hist["High"] - hist["Low"]) / c).values,  # ② 當日振幅
        "oc_change": ((c - hist["Open"]) / hist["Open"]).values,  # ③ 開盤到收盤漲跌
        "ma5_gap": (c / c.rolling(5).mean() - 1).values,  # ④ 5 日均線乖離
        "ma20_gap": (c / c.rolling(20).mean() - 1).values,  # ⑤ 20 日均線乖離
        "vol20": c.pct_change().rolling(20).std().values,  # ⑥ 20 日波動度
        "log_volume_chg": np.log(hist["Volume"].replace(0, np.nan)).diff().values,  # ⑦ 成交量變化
    })
    delta = c.diff()  # 每日漲跌
    gain = delta.clip(lower=0).rolling(14).mean()  # 14 日平均漲幅
    loss = (-delta.clip(upper=0)).rolling(14).mean()  # 14 日平均跌幅
    df["rsi14"] = (100 - 100 / (1 + gain / (loss + 1e-9))).values  # ⑧ RSI 相對強弱指標
    # 目標：第 t 列 → 第 t+1 日報酬。最後一列沒有目標，但保留下來做「明日預測」
    df["target"] = df["ret"].shift(-1).values  # 隔天報酬＝預測目標
    df = df.dropna(subset=features).reset_index(drop=True)

    n = len(df)
    i_tr, i_va = int(n * 0.70), int(n * 0.85)
    scaler = StandardScaler().fit(df.loc[:i_tr - 1, features])
    feat = scaler.transform(df[features])
    tgt = df["target"].values * 100

    # 樣本 t：用第 t-19 ~ t 日特徵（第 t 日收盤後皆已知），預測第 t+1 日報酬
    ts = np.arange(window - 1, n)  # 每個可預測的日子
    X = np.array([feat[t - window + 1:t + 1].ravel() for t in ts])  # 20 天 × 8 特徵 → 160 維
    y = tgt[ts]  # 對應的隔天報酬

    is_tr = (ts < i_tr - 1) & ~np.isnan(y)   # 目標日也落在訓練期內
    is_va = (ts >= i_tr) & (ts < i_va)  # 驗證期
    is_te = ts >= i_va  # 測試期

    model = RandomForestRegressor(n_estimators=100, random_state=42)  # 100 棵決策樹，固定亂數種子
    model.fit(X[is_tr], y[is_tr])  # 只用訓練期資料訓練

    # 驗證期＋測試期都做預測，用來計算過去誤差
    is_eval = is_va | is_te
    t_eval = ts[is_eval]
    pred_eval = model.predict(X[is_eval])
    y_eval = y[is_eval]

    # 第 s 日的預測誤差要到第 s+1 日收盤才知道；
    # 因此第 t 日可用的是第 t-1 日以前的誤差 → shift(1)
    err = pd.Series(np.abs(y_eval - pred_eval))  # 每天的預測誤差
    recent_err = err.shift(1).rolling(err_window, min_periods=5).mean().values  # 只取到前一天的近期平均誤差

    va_mask = t_eval < i_va
    vol_all = df["vol20"].values
    # 門檻都只用「截至第 t 日」的資料：
    #   波動：過去一年 Vol20 的第 80 百分位（會隨市場波動水準調整）
    #   誤差：從驗證期開始累積的「近期誤差」的第 80 百分位
    vol_thresh_all = (df["vol20"].rolling(vol_lookback, min_periods=120)
                      .quantile(pct / 100).values)
    err_thresh_all = (pd.Series(recent_err).expanding(min_periods=20)
                      .quantile(pct / 100).values)

    te_mask = ~va_mask
    t_te = t_eval[te_mask]
    pred_te = pred_eval[te_mask]
    y_te = y_eval[te_mask]
    rerr_te = recent_err[te_mask]
    ethr_te = err_thresh_all[te_mask]
    vol_te = vol_all[t_te]
    vthr_te = vol_thresh_all[t_te]
    close_te = df["close"].values[t_te]

    levels = []  # 存放每天的燈號
    for r_pred, v_now, v_thr, e_recent, e_thr in zip(pred_te, vol_te, vthr_te, rerr_te, ethr_te):
        if r_pred < -1.5 or v_now >= v_thr:  # 預估大跌，或波動偏高
            levels.append("High")  # → 高風險
        elif r_pred < 0 or (not np.isnan(e_recent) and e_recent >= e_thr):  # 預估下跌，或模型近期常猜錯
            levels.append("Medium")  # → 中風險
        else:
            levels.append("Low")  # → 低風險

    alert_df = pd.DataFrame({
        "Date": pd.to_datetime(df["date"].values[t_te]).strftime("%Y/%m/%d"),
        "ActualClose": np.round(close_te, 2),
        "PredClose": np.round(close_te * (1 + pred_te / 100), 2),
        "PredRetPct": np.round(pred_te, 3),
        "ActualRetPct": np.round(y_te, 3),   # 最後一列為 NaN → 輸出空白
        "Vol20": np.round(vol_te, 4),
        "RiskLevel": levels,
    })

    csv_path = os.path.normpath(os.path.join(out_dir, f"risk_alerts_{code}.csv"))
    old_last = last_date_in(csv_path)
    new_last = alert_df["Date"].iloc[-1]
    # Yahoo 偶爾會暫時少給最後一天（或 GitHub 排程延遲時資料尚未齊全），
    # 這種情況只是「這次不必更新」，保留原本的 CSV 即可，不算失敗
    if old_last and new_last < old_last:
        print(f"{code} Yahoo 資料只到 {new_last}，比現有的 {old_last} 舊，保留原本的 CSV（略過）")
        continue
    # Yahoo 的還原權息股價每次下載都有極小的浮點誤差，會讓模型結果微幅變動；
    # 因此沒有新交易日（例如休市）時不覆寫，避免無意義的更新
    if old_last == new_last and not force:
        print(f"{code} 沒有新交易日（最後仍為 {new_last}），不更新")
        continue
    alert_df.to_csv(csv_path, index=False, lineterminator="\n")
    updated.append(code)
    counts = alert_df["RiskLevel"].value_counts().to_dict()
    print(f"已產出 {csv_path}（{len(alert_df)} 筆，{alert_df['Date'].iloc[0]} ~ {alert_df['Date'].iloc[-1]}，{counts}）"
          f" 最後一日 vol門檻={vthr_te[-1]:.4f} 誤差門檻={ethr_te[-1]:.3f}")

print(f"已更新：{', '.join(updated) if updated else '無'}")
if failed:
    print(f"以下標的未更新：{', '.join(failed)}")
    # 全部都抓不到資料時才以錯誤結束，讓 GitHub Actions 顯示紅燈並寄通知
    if len(failed) == len(tickers):
        sys.exit(1)
