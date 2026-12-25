# EgxSharp

> **Work in progress. Not final. Not for production use yet.**
> Versions stay at 0.x until 1.0. APIs may change without notice.

EgxSharp مكتبة .NET لبيانات البورصة المصرية (EGX): الأسعار اليومية وأحجام التداول، قيم المؤشرات،
التوزيعات والـ splits مع تعديل الأسعار، بيانات الشركات والقطاعات، القوائم المالية، الإفصاحات،
والـ technical indicators (SMA و EMA و RSI و MACD و Bollinger Bands).

**المكتبة مابتوزّعش أي بيانات سوق.** هي بتقرا البيانات اللي من حقك تستخدمها (ملفاتك أو حساب عند مزوّد بيانات)
وبتنضّفها وتوحّدها في شكل واحد. اقرا [DISCLAIMER.md](DISCLAIMER.md).

English README: [README.md](README.md) · الشرح الكامل (إنجليزي): [docs/](docs/README.md)

## تشغيل سريع

محتاج .NET 10 SDK.

```bash
dotnet build EgxSharp.slnx
dotnet test EgxSharp.slnx
dotnet run --project src/EgxSharp.Web --urls http://127.0.0.1:5080   # موقع الـ demo
dotnet run --project src/EgxSharp.Api --urls http://127.0.0.1:5090   # الـ API
```

الاتنين بيقروا من `samples/data` افتراضيًا، ودي **بيانات مصطنعة** لخمس شركات ومؤشرين مش حقيقيين.
عشان تشغّلهم على بياناتك: `--EgxSharp:DataDirectory=/path/to/data`.

## مصادر البيانات

| المصدر | الوضع |
| --- | --- |
| فولدر CSV/JSON محلي | الافتراضي. بياناتك ومسئوليتك. |
| EODHD | اختياري ومقفول افتراضيًا، محتاج مفتاح API بتاعك. |
| موقع EGX | مش مستخدم لحد ما شروط الاستخدام تتأكد. |
| Yahoo Finance | مش موجود، بياناته للاستخدام الشخصي بس. |

## الترخيص

[MIT](LICENSE). مش نصيحة استثمار.
