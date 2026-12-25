# Data folder format

`FileDataSource` reads one folder. Every file is optional: a missing file gives an empty list.
Dates are `yyyy-MM-dd`. Numbers use a dot as the decimal separator. CSV files have a header row;
column names are matched case-insensitively, unknown columns are ignored, and fields may be quoted.

```
my-data/
  securities.json
  sectors.json
  prices/{SYMBOL}.csv
  indices/{CODE}.csv
  dividends.csv
  splits.csv
  financials/{SYMBOL}.json
  disclosures.json
```

Tickers are normalized everywhere, so `COMI`, `comi`, `COMI.CA`, `COMI.EGX` and `EGX:COMI` all
mean `COMI`. Price and financials files are named with the normalized ticker.

## securities.json

```json
[
  {
    "symbol": "SMPBK",
    "isin": null,
    "nameEn": "Sample Bank (synthetic)",
    "nameAr": "بنك تجريبي (بيانات مصطنعة)",
    "sector": "BANKS",
    "currency": "EGP",
    "isActive": true,
    "aliases": ["SMPBK.CA", "SMPBK.EGX"]
  }
]
```

`symbol` and `nameEn` are required. `sector` should match a `code` in `sectors.json`.

## sectors.json

```json
[ { "code": "BANKS", "nameEn": "Banks", "nameAr": "بنوك" } ]
```

## prices/{SYMBOL}.csv

| Column | Required | Notes |
| --- | --- | --- |
| Date | yes | trading day |
| Open, High, Low, Close | yes | in the security's currency |
| Volume | yes | shares traded |
| Turnover | no | traded value; if missing, the volume summary uses Close × Volume |

```csv
Date,Open,High,Low,Close,Volume,Turnover
2026-01-04,80.10,81.25,79.90,81.00,2150000,174150000
```

Prices are stored as traded (not adjusted). Ask for adjusted prices when reading.

## indices/{CODE}.csv

| Column | Required |
| --- | --- |
| Date, Close | yes |
| Open, High, Low | no |

The file name (without `.csv`) is the index code, for example `EGX30.csv`.

## dividends.csv

| Column | Required | Notes |
| --- | --- | --- |
| Symbol | yes | |
| ExDate | yes | first day the share trades without the dividend |
| AmountPerShare | yes | cash per share |
| Currency | no | default `EGP` |
| PaymentDate | no | |

## splits.csv

| Column | Required | Notes |
| --- | --- | --- |
| Symbol, Date | yes | `Date` is the first day at the new share count |
| Ratio | yes | new shares per old share |

Examples: a 2-for-1 split is `2`. A bonus issue of 1 free share for every 4 held is `1.25`.
A 1-for-10 reverse split is `0.1`.

## financials/{SYMBOL}.json

```json
[
  {
    "type": "Income",
    "period": "Annual",
    "periodEnd": "2025-12-31",
    "currency": "EGP",
    "items": { "Revenue": 1500000000, "NetIncome": 210000000 }
  }
]
```

`type` is `Income`, `BalanceSheet` or `CashFlow`. `period` is `Annual` or `Quarterly`.
Line-item names are free text; use the same names across periods so they line up.

## disclosures.json

```json
[
  {
    "symbol": "SMPBK",
    "date": "2026-03-01",
    "title": "Board approves annual results",
    "titleAr": "مجلس الإدارة يعتمد النتائج السنوية",
    "category": "Results",
    "sourceUrl": "https://example.com/disclosure.pdf"
  }
]
```
