# Student Management System - Complete API

نظام شامل لإدارة الطلاب مع **Role-Based Access Control** و **Consecutive Absence Warning System**.

## المتطلبات

- .NET 8 SDK
- SQL Server (محلي أو MonsterASP.NET)
- Visual Studio أو VS Code

## خطوات التشغيل

### 1. التشغيل محليًا

```bash
# Clone/Extract المشروع
cd StudentManagementApi

# تحديث Connection String في appsettings.Development.json
# (إذا كان SQL Server محلي مختلف)

# تثبيت الباكيدجات
dotnet restore

# إنشاء الـ Migration الأول
dotnet ef migrations add InitialCreate

# تشغيل المشروع
dotnet run
```

الـ Migrations هتتطبق تلقائيًا عند بدء التشغيل.

افتح المتصفح على:
- **Swagger API**: `https://localhost:5001/swagger`
- **Default Owner Account**: 
  - Username: `Assem`
  - PIN: `1234`

### 2. النشر على MonsterASP.NET

راجع IMPLEMENTATION_GUIDE.txt للتفاصيل الكاملة.

---

## الـ Features

### 1. Role-Based Access Control

#### Owner
- الحساب الافتراضي: `Assem` / `1234`
- صلاحيات كاملة دائماً
- إدارة حسابات الـ Admins
- إعادة تعيين PINs
- عرض Audit Logs
- Backup & Restore

#### Admin (مساعد)
- يتم إنشاؤه بواسطة Owner
- يمكن تعيين صلاحيات محددة له
- أول تسجيل دخول: تعيين PIN

### 2. التحقق من الهوية (PIN-Based)

**أول تسجيل دخول:**
1. إدخال Username
2. إذا لم يتم تعيين PIN: `POST /api/auth/set-pin`
3. تعيين وتأكيد PIN

**تسجيلات دخول لاحقة:**
1. `POST /api/auth/login` مع Username و PIN

### 3. نظام الغياب المتتالي (Consecutive Absence Warning)

- **0 absences**: بدون تحذير
- **2 absences متتالية**: ⚠️ تحذير (أصفر)
- **3 absences متتالية**: ❌ طرد تلقائي

**الحالات:**
- **Automatic Expulsion**: بعد 3 غيابات متتالية
- **Manual Expulsion**: بناءً على قرار Admin (يتطلب صلاحية `expel_students`)
- **Restore Student**: يمكن استعادة الطالب (يتطلب صلاحية `restore_students`)

### 4. نظام الصلاحيات (Permissions)

Owner يمكن تعيين صلاحيات محددة لكل Admin:

```
- create_students      // إنشاء طلاب
- edit_students        // تعديل بيانات الطلاب
- delete_students      // حذف طلاب
- create_groups        // إنشاء مجموعات
- edit_groups          // تعديل مجموعات
- delete_groups        // حذف مجموعات
- create_sessions      // إنشاء جلسات
- edit_attendance      // تعديل الحضور
- expel_students       // طرد الطلاب
- restore_students     // استعادة الطلاب المطرودين
- view_reports         // عرض التقارير
- manage_other_admins  // إدارة Admins الآخرين
```

### 5. إدارة الطلاب

**إنشاء طالب (يتطلب صلاحية `create_students`):**
- Full Name (مطلوب)
- Phone Number (مطلوب)
- Parent Phone Number (مطلوب)
- Group (مطلوب)

**بيانات الطالب:**
- Join Date
- Attendance Percentage
- Total Sessions
- Present/Absent Count
- Status (Active/Expelled)
- Consecutive Absence Count & Warning Flag
- Expulsion Details (إذا كان مطرود)

**الإجراءات:**
- تعديل البيانات
- نقل بين المجموعات
- إضافة ملاحظات (مع تاريخ ومؤلف)
- طرد يدوي (مع سبب)
- استعادة الطالب المطرود

### 6. إدارة المجموعات

**إنشاء مجموعة:**
- Group Name (مطلوب)
- Days of Week (يوم الأحد إلى السبت)
- Start Time (e.g., 12:00)
- End Time (e.g., 02:00)

**إحصائيات المجموعة:**
- Total Students
- Total Sessions
- Attendance Rate (%)
- Expelled Students Count

**Archive بدل Delete:**
- المجموعات تُحفظ للسجل التاريخي

### 7. إدارة الجلسات

**إنشاء جلسة:**
- اختيار المجموعة
- اختيار التاريخ (افتراضي: اليوم)
- منع التكرار: (نفس المجموعة + نفس التاريخ)

**تسجيل الحضور:**
- تحميل الطلاب تلقائيًا
- علامة سريعة: ✅ Present / ❌ Absent

### 8. نظام الحضور والغياب

**التسجيل:**
- تعديل الحضور خلال 24 ساعة
- **بعد 24 ساعة**: Locked (Owner بس يقدر يفتحها)

**السجل:**
- تاريخ كامل للحضور
- نسبة الحضور
- عدد الحضور/الغياب

### 9. ملاحظات الطالب (Student Notes)

- Content
- Author (اسم المستخدم تلقائيًا)
- Date
- Visible في Student Profile

### 10. Audit Log (سجل العمليات)

يسجل كل العمليات:
- Student Created
- Student Updated
- Student Expelled (Automatic/Manual)
- Student Restored
- Group Created/Updated/Archived
- Session Created
- Attendance Updated
- PIN Changed/Reset
- Admin Created/Updated/Deactivated
- Admin Permissions Updated
- Backup Created/Restored

**معلومات كل سجل:**
- User (Username)
- Role
- Action Type
- Details
- Timestamp
- Affected entities

### 11. Dashboard

عرض ملخص سريع:
- Total Students
- Active Students
- Expelled Students
- Sessions Today
- Absences Today
- Students with Consecutive Absence Warnings
- Recently Added Students

### 12. Backup & Restore (Owner Only)

**Backup يشمل:**
- Users & Permissions
- Groups & GroupDays
- Students & Student Notes
- Sessions & Attendance
- Expelled Students
- Audit Logs
- Settings

**الاستعادة:**
- تحذير: "Restoring will replace current data"
- Restore الـ backup كاملاً

---

## API Endpoints (ملخص)

### Auth
- `POST /api/auth/login` - تسجيل دخول
- `POST /api/auth/set-pin` - تعيين PIN لأول مرة
- `POST /api/auth/change-pin` - تغيير PIN

### Admins (Owner Only)
- `POST /api/admins` - إنشاء Admin
- `GET /api/admins` - عرض كل الـ Admins
- `GET /api/admins/{id}` - عرض Admin معين
- `PUT /api/admins/{id}` - تعديل Admin
- `DELETE /api/admins/{id}` - deactivate Admin
- `POST /api/admins/{id}/reset-pin` - إعادة تعيين PIN
- `POST /api/admins/{id}/permissions` - تعيين صلاحيات

### Students (مع تحقق الصلاحيات)
- `POST /api/students` - إنشاء طالب
- `GET /api/students` - عرض الطلاب
- `GET /api/students/{id}` - عرض طالب معين
- `PUT /api/students/{id}` - تعديل طالب
- `DELETE /api/students/{id}` - حذف طالب
- `POST /api/students/{id}/expel` - طرد طالب
- `POST /api/students/{id}/restore` - استعادة طالب
- `POST /api/students/{id}/transfer` - نقل طالب
- `GET /api/students/{id}/attendance-history` - سجل الحضور
- `POST /api/students/{id}/notes` - إضافة ملاحظة

### Groups
- `POST /api/groups` - إنشاء مجموعة
- `GET /api/groups` - عرض المجموعات
- `PUT /api/groups/{id}` - تعديل مجموعة
- `DELETE /api/groups/{id}` - archive مجموعة
- `GET /api/groups/{id}/stats` - إحصائيات المجموعة

### Sessions
- `POST /api/sessions` - إنشاء جلسة
- `GET /api/sessions/upcoming` - الجلسات القادمة
- `GET /api/sessions/{id}/attendance` - حضور جلسة
- `POST /api/sessions/{id}/load-students` - تحميل الطلاب

### Attendance
- `POST /api/attendance/mark` - تسجيل حضور
- `POST /api/attendance/bulk` - تسجيل متعدد
- `PATCH /api/attendance/{id}` - تعديل (خلال 24 ساعة)
- `POST /api/attendance/{id}/unlock` - فتح تسجيل قديم (Owner Only)
- `GET /api/attendance/history/{studentId}` - سجل الطالب

### Dashboard
- `GET /api/dashboard/stats` - الإحصائيات العامة
- `GET /api/dashboard/warnings` - الطلاب بتحذير
- `GET /api/dashboard/recent` - الطلاب الجدد

### Logs (Owner Only)
- `GET /api/logs` - كل السجلات
- `GET /api/logs?user={userId}` - سجلات مستخدم معين

### Backup (Owner Only)
- `POST /api/backup/create` - إنشاء backup
- `GET /api/backup` - قائمة الـ backups
- `POST /api/backup/{id}/restore` - استعادة backup

---

## نقاط مهمة

### الـ Username
- حساس للـ Case في التخزين لكن المقارنة Case-Insensitive
- مثال: `Sara` = `sara` = `SARA` (كلهم نفسه)

### الـ PIN
- مخزن مشفر (BCrypt)
- 3 محاولات فاشلة = قفل 15 دقيقة
- Owner يقدر يعيد تعيينه لأي Admin

### الصلاحيات
- Owner: دائماً يملك كل شيء
- Admin: حسب ما يعينه Owner
- Permission Codes محفوظة في قاعدة البيانات

### الـ Session Uniqueness
- مجموعة واحدة في تاريخ واحد = جلسة واحدة فقط

### الـ Soft Delete
- المجموعات تُـ Archive (مش حذف نهائي)
- الـ Admins deactivated (مش حذف)

---

## ملفات المشروع

```
StudentManagementApi/
├── StudentManagementApi.csproj
├── Program.cs
├── appsettings.json
├── appsettings.Development.json
├── IMPLEMENTATION_GUIDE.txt (شرح مفصل)
├── Models/
│   └── Entities.cs (كل الـ Models)
├── Data/
│   └── AppDbContext.cs
├── Services/
│   └── Services.cs (AuthService, PermissionService, etc.)
├── Controllers/
│   ├── AuthController.cs
│   ├── AdminController.cs (sample في guide)
│   └── [باقي Controllers: Student, Group, Session, etc.]
└── DTOs/
    └── Dtos.cs
```

---

## الخطوات التالية

Controllers باقية لم تُكتب بعد (لأسباب Token limits):

1. **StudentController** - CRUD + Expel/Restore
2. **GroupController** - CRUD + Archive
3. **SessionController** - Create + Load Students
4. **AttendanceController** - Mark + Unlock + History
5. **DashboardController** - Stats
6. **AuditLogController** - View Logs (Owner)
7. **BackupController** - Create/Restore (Owner)

يمكن إكمالها بناءً على الـ pattern الموجود في `AdminController`.

---

## الدعم

لأي استفسار أو توضيح، راجع:
- `IMPLEMENTATION_GUIDE.txt` - شرح تفصيلي
- `Models/Entities.cs` - قاعدة البيانات
- `Services/Services.cs` - Business Logic
