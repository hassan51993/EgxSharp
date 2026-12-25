# Market holidays

The Egyptian Exchange trades Sunday to Thursday. When a weekday has no bar, the cleaner reports it as
`MissingTradingDay`, because it could be missing data. Put known closures in `holidays.csv` in the data
folder and they are no longer reported.

```csv
Date,Name,NameAr
2026-01-07,Coptic Christmas,عيد الميلاد المجيد
```

| Column | Required |
| --- | --- |
| Date | yes |
| Name | yes |
| NameAr | no |

EgxSharp does not ship a holiday list. Official closures, including religious holidays that move each
year, are announced by the exchange, so take dates from its announcements.

- `FileDataSource` reads the file; `EgxClient.GetHolidaysAsync()` returns it.
- `EgxClient.GetDailyBarsAsync` adds these dates to `CleanOptions.Holidays` automatically, together with
  any dates you pass yourself.
- The API serves them at `GET /api/holidays?year=2026`.
