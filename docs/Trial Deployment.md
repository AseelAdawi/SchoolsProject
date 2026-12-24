# نسخة تجريبية عامة

## الخطة المختارة

للتجربة الأولى يُنشر الخادم على Render بخطة Free، وتكون قاعدة PostgreSQL على Supabase Free. الخادم الواحد يخدم لوحة الويب وواجهة `/api` التي يستخدمها تطبيق Flutter، لذلك لا يحتاج التطبيق إلى خادم منفصل.

هذه بيئة تجربة وليست إنتاجًا نهائيًا: خدمة Render المجانية قد تتوقف عند عدم الاستخدام، وSupabase قد يوقف مشروع Free بعد فترة من قلة النشاط. لا تُستخدم بيانات طلاب حقيقية قبل تفعيل النسخ الاحتياطي والخطة المدفوعة.

## قبل النشر

1. أنشئ مشروع PostgreSQL مجانيًا في Supabase وانسخ رابط الاتصال الخاص بـ **Transaction pooler** أو رابط PostgreSQL المباشر.
2. تأكد أن الرابط يحتوي على `SSL Mode=Require` أو أضفها إلى نهايته حسب صيغة Supabase.
3. أنشئ مستودعًا في GitHub واربطه بحساب Render.
4. في Render اختر **New → Blueprint** وارفع `render.yaml`، أو أنشئ Web Service من المستودع واختر Docker.

## متغيرات Render المطلوبة

```text
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://0.0.0.0:10000
ConnectionStrings__Default=<Supabase PostgreSQL connection string>
Jwt__Key=<random secret of at least 32 characters>
Owner__Email=<platform owner email>
Owner__Password=<strong temporary password>
Owner__Name=<platform owner name>
```

يُشغّل `render.yaml` ترحيلات EF Core قبل تشغيل الخدمة. لا تضع هذه القيم في GitHub أو في الملفات الملتزم بها.

## التطبيق

بعد ظهور رابط Render، يكون عنوان التطبيق هو نفس الرابط من دون `/api`:

```bash
flutter pub get
flutter build apk --release --dart-define=API_BASE_URL=https://<render-service>.onrender.com
```

يمكن توزيع ملف APK التجريبي على المستخدمين. ولتشغيل نسخة الويب من Flutter:

```bash
flutter build web --release --dart-define=API_BASE_URL=https://<render-service>.onrender.com
```

## Hostinger لاحقًا

Hostinger ليس استضافة مجانية لـ ASP.NET Core؛ يحتاج VPS. عند شراء VPS يتم نشر نفس Docker image خلف Nginx وHTTPS، ثم نقل متغيرات البيئة وقاعدة البيانات أو استخدام PostgreSQL مُدار. لا نربط بيانات الإنتاج بنسخة التجربة المجانية.

## لوحة مالك المنصة

حساب `PlatformOwner` يفتح `/platform` ويعرض:

- عدد المدارس والطلاب والمعلمين والأهل.
- حسابات كل مدرسة مع الاسم والبريد والهاتف والدور والحالة.
- تفعيل أو إيقاف مدرسة.
- تفعيل أو إيقاف حساب مدير أو معلم أو ولي أمر.

لا تعرض اللوحة كلمات المرور ولا تسمح بنقل حساب بين المدارس.
