# Good first issues

Small, self-contained tasks for a first contribution. Each one needs no real market data.

| Task | Where | Size |
| --- | --- | --- |
| Add a Weighted Moving Average (WMA) indicator with tests | `src/EgxSharp/Indicators` | small |
| Add Average True Range (ATR), which needs high/low/close | `Indicators`, `EgxClient.GetIndicatorAsync` | medium |
| Add Stochastic Oscillator (%K, %D) | `Indicators` | medium |
| Return 404 instead of 200 for an unknown symbol on the demo site | `src/EgxSharp.Web` | small |
| Add weekly and monthly bars built from daily bars | `src/EgxSharp` | medium |
| Add a `/api/securities/{symbol}/summary` endpoint (last close, 52-week high/low, average volume) | `src/EgxSharp.Api` | small |
| Show the data-quality issues per kind as a small chart on the demo site | `src/EgxSharp.Web` | small |
| Add an Arabic translation of `docs/getting-started.md` | `docs/` | small |
| Add XML doc comments to every public member of `EgxClient` | `src/EgxSharp` | small |
| Add property-based tests for the indicators (lengths, nulls, bounds) | `tests/EgxSharp.Tests` | medium |
| Add a dark mode to the demo site | `src/EgxSharp.Web/wwwroot/app.css` | small |
| Let the sample generator take a start and end date from the command line | `tools/EgxSharp.SampleGen` | small |
