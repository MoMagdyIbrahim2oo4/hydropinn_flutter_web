# HydroPINN — منصة التنبؤ بحركة المياه الجوفية (نسخة Flutter Web)

> AI integration status: The original dashboard remains a synthetic Egypt-context demo. The separate Chennai station lookup is sourced from the provided decision matrix. PINN inference remains disabled until scientific validation and a model artifact are available. See docs/AI_SYSTEM_ARCHITECTURE.md and docs/SETUP_GUIDE.md.

The .NET AI backend (`backend/`, ASP.NET Core on .NET 10) supports deterministic station lookups and grounded retrieval over attributed official-source summaries. Optional LLM generation uses a backend-only key. See docs/SETUP_GUIDE.md for running the API and client, and artifacts/ for reproducible data-quality and split reports.

PINN research and validation findings, including why inference remains gated, are documented in docs/PINN_DEVELOPMENT_REPORT.md, docs/PHYSICAL_MODEL_DOCUMENTATION.md, and docs/PINN_EVALUATION_REPORT.md.

## تشغيل الـ Backend (.NET 10)

يتطلب .NET SDK 10. من جذر المستودع في PowerShell:

```powershell
$env:HYDROPINN_STATION_MATRIX = 'C:\path\to\standard_pinn_decision_support_matrix.csv'
$env:HYDROPINN_COORDINATE_CRS = 'EPSG:4326'
dotnet run --project backend/src/HydroPinn.Api
```

- الاختبارات: `dotnet test backend/HydroPinn.slnx`
- تقارير جودة البيانات والانقسامات: `dotnet run --project backend/src/HydroPinn.DataTool -- --dataset C:\path\to\groundwater_pinn_dataset.csv --out artifacts`
- نفس عقد الـ API القديم بالضبط: `GET /api/v1/health/live`, `GET /api/v1/health/ready`, `POST /api/v1/stations/decision-support:lookup`, `POST /api/v1/assistant/ask`, `POST /api/v1/pinn/predict`, `POST /api/v1/pinn/demo:predict`.

تحويل كامل ومطابق 1:1 لمنصة **HydroPINN (الإصدار 2.4)** من HTML/CSS/JS إلى تطبيق **Flutter Web** متكامل يدعم العربية (RTL) والإنجليزية (LTR)، الثيم الليلي والنهاري، والرسوم البيانية العلمية المخصصة عبر `CustomPainter`.

## المميزات المحولة بالكامل
1. **الشاشات الستة (6 Views)**:
   - **نظرة عامة (`Overview`)**: المؤشرات الرئيسية الأربعة، الخريطة الحرارية المصغرة للمنسوب، منحنى تطور المنسوب عند البئر، وتصنيف المخاطر مع التوصية التشغيلية.
   - **استكشاف الخزان (`Explore`)**: خريطة حرارية تفاعلية بدقة 50×50 مع استيفاء ثنائي الخطوط (Bilinear Interpolation)، خطوط تساوي المنسوب (Contours)، فحص أي خلية بالنقر أو التمرير، تشغيل/إيقاف الحركة الزمنية، ومنحنيات المقاطع العرضية (شرق–غرب وشمال–جنوب).
   - **مقارنة السيناريوهات (`Compare`)**: مقارنة جنباً إلى جنب بين أي سيناريوهين (أ، ب) مع خريطة الفارق المكاني المعمّمة بفلتر 3×3، جدول المقارنة التفصيلي، ومنحنى مسار البئرين عبر 30 يوماً.
   - **المخاطر والقرار (`Risk & Decision`)**: عداد المخاطر نصف الدائري، أداة البحث العكسي عن القرار (`Goal Seek`) لحساب أقصى معدل ضخ آمن، بطاقات التوصيات، وخريطة مصر التفاعلية للأحواض الجوفية الأربعة (غرب الدلتا، غرب المنيا، الفرافرة، توشكى).
   - **دقة النموذج (`Model Accuracy`)**: مقارنة سرعة ودقة نموذج HydroPINN مقابل المحاكي العددي `MODFLOW-2005`، مصفوفة الخطأ الكاملة (10 سيناريوهات × 33 خطوة زمنية)، ومنحنى RMSE عبر الزمن.
   - **البيانات والتصدير (`Data & Export`)**: جدول سيناريوهات المحاكاة العشرة مع التصفير والفرز، تصدير CSV، حفظ السيناريوهات، ومواصفات عقد الـ REST API الخاص بـ `.NET 8`.
2. **الأدوات التفاعلية**:
   - **لوحة الأوامر السريعة (`Command Palette`)**: تعمل بالضغط على `Ctrl+K` أو زر البحث العلوي.
   - **الجولة التعريفية التفاعلية (`Guided Tour`)**: من 7 خطوات متتابعة.
   - **درج السيناريوهات المحفوظة (`Saved Scenarios Drawer`)**: لحفظ ومقارنة واسترجاع الإعدادات.
   - **اختصارات لوحة المفاتيح**: `ArrowLeft` / `ArrowRight` للتنقل الزمني، `Space` لتشغيل/إيقاف العرض الزمني، `Ctrl+K` للبحث، `Escape` لإغلاق النوافذ.

## هيكل المشروع
```text
hydropinn_flutter_web/
├── pubspec.yaml
├── analysis_options.yaml
├── assets/
│   └── data/
│       └── hydro_data.json       # بيانات MODFLOW-2005 و PINN الكاملة (617 KB)
├── web/
│   ├── index.html
│   └── manifest.json
├── backend/                      # .NET 10 backend (ASP.NET Core minimal API + Core + DataTool + xUnit tests)
│   ├── HydroPinn.slnx
│   ├── src/
│   │   ├── HydroPinn.Api/        # HTTP endpoints and CORS
│   │   ├── HydroPinn.Core/       # station lookup, RAG/BM25, LLM providers, PINN gates, data pipeline
│   │   └── HydroPinn.DataTool/   # CLI for data-quality and split reports
│   └── tests/HydroPinn.Tests/    # xUnit unit + API integration tests
├── knowledge/                    # attributed CGWB / Egypt source summaries (JSONL)
├── docs/                         # architecture, setup, validation and data reports
├── ai/pinn/                      # research scripts and synthetic PINN benchmark (PyTorch, optional)
└── lib/
    ├── main.dart                 # نقطة الدخول الرئيسية والتطبيق المتكامل
    ├── core/
    │   ├── theme/
    │   │   └── app_theme.dart    # ألوان وثيمات الوضع الليلي والنهاري
    │   └── localization/
    │       └── app_localizations.dart # قاموس الترجمة الكامل (AR / EN)
    ├── models/
    │   └── hydro_models.dart     # نماذج البيانات والسيناريوهات والمقاييس
    ├── state/
    │   └── hydro_controller.dart # إدارة الحالة والعمليات الحسابية (Goal Seek, Grids)
    └── widgets/
        └── custom_painters.dart  # محرك الرسوم العلمية (Heatmap, Line, Bar, Matrix, Gauge, Egypt Map)
```

## طريقة التشغيل على جهازك
1. فك ضغط الملف `hydropinn_flutter_web.zip`.
2. افتح المجلد في **VS Code** أو **Android Studio**.
3. نفّذ الأوامر التالية في الطرفية (PowerShell / Terminal):
```bash
flutter pub get
flutter run -d chrome
```
4. لبناء نسخة الإنتاج (Production Release):
```bash
flutter build web --release
```
