# Technical indicators

All indicators work on closing prices, oldest first. Each output list has the same length as the
input; positions without enough history are `null`.

Through `EgxClient.GetIndicatorAsync` (and the API), prices are adjusted by default and the client
reads 300 extra calendar days before the start date, so the first requested day already has a value
when the history exists. The result is trimmed back to the requested range.

| Indicator | Call | Default | Output lines |
| --- | --- | --- | --- |
| Simple moving average | `TechnicalIndicators.Sma(values, period)` | period 20 | `sma` |
| Exponential moving average | `TechnicalIndicators.Ema(values, period)` | period 20 | `ema` |
| Relative Strength Index | `TechnicalIndicators.Rsi(values, period)` | period 14 | `rsi` |
| MACD | `TechnicalIndicators.Macd(values, fast, slow, signal)` | 12, 26, 9 | `macd`, `signal`, `histogram` |
| Bollinger Bands | `TechnicalIndicators.Bollinger(values, period, width)` | 20, 2 | `middle`, `upper`, `lower` |

## Formulas

**SMA** over `n` values: the mean of the last `n` closes. First value at position `n − 1`.

**EMA** with `k = 2 / (n + 1)`: the first value (position `n − 1`) is the SMA of the first `n` closes;
after that `EMA_t = close_t × k + EMA_(t−1) × (1 − k)`.

**RSI** (Wilder): over the first `n` changes, average gain and average loss are plain means. After that
`avg = (previous avg × (n − 1) + today's gain or loss) / n`. `RSI = 100 − 100 / (1 + avgGain / avgLoss)`.
If there are no losses, RSI is 100 (or 50 when there are no gains either). First value at position `n`.

**MACD**: `EMA(fast) − EMA(slow)`. The signal line is the EMA of the MACD line over `signal` values,
starting where the MACD line starts. Histogram = MACD − signal. With defaults, MACD starts at position 25
and the signal at position 33.

**Bollinger**: middle = SMA(n); upper and lower = middle ± `width` × population standard deviation of
the same `n` closes.

## Example

```csharp
var closes = bars.Select(b => (double)b.Close).ToList();
var rsi = TechnicalIndicators.Rsi(closes);           // 14
var bands = TechnicalIndicators.Bollinger(closes);   // 20, 2
```
