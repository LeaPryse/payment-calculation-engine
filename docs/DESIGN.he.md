<div dir="rtl">

# מנוע חישוב תשלומים — מסמך תכנון

## 1. פערים, סיכונים ושאלות פתוחות
<table dir="rtl" align="right" style="direction:rtl;text-align:right;width:100%">
<thead><tr><th align="right" style="text-align:right;direction:rtl">#</th><th align="right" style="text-align:right;direction:rtl">נושא</th><th align="right" style="text-align:right;direction:rtl">שאלה / סיכון</th><th align="right" style="text-align:right;direction:rtl">ההנחה בשלד</th></tr></thead>
<tbody>
<tr><td align="right" style="text-align:right;direction:rtl">1</td><td align="right" style="text-align:right;direction:rtl">סתירה בשכבות</td><td align="right" style="text-align:right;direction:rtl">שכבה 2 "עצמאית", אך <code>ThirdPartyCap</code> מחושב מהיתרה אחרי <code>MunicipalityOffset</code>. סדר שרירותי או מקבילי ייתן סכום שגוי.</td><td align="right" style="text-align:right;direction:rtl"><code>Layer</code> + <code>DependsOn</code> מפורש, נבדק בעליית המערכת.</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">2</td><td align="right" style="text-align:right;direction:rtl">משמעות ThirdPartyCap</td><td align="right" style="text-align:right;direction:rtl">"Cap" מרמז על תקרה, הטקסט אומר "אחוז מהיתרה".</td><td align="right" style="text-align:right;direction:rtl">שורה שלילית: <code>-(pct × (BaseCare + MunicipalityOffset))</code>. לאישור בעל המוצר.</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">3</td><td align="right" style="text-align:right;direction:rtl">בסיס המע"מ</td><td align="right" style="text-align:right;direction:rtl">האם קיזוזים והשתתפות צד ג' מקטינים את בסיס המע"מ?</td><td align="right" style="text-align:right;direction:rtl">מע"מ על הנטו, דגל <code>IsVatable</code> לכל רכיב. לאישור.</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">4</td><td align="right" style="text-align:right;direction:rtl">חלוקה יחסית ושינוי באמצע חודש</td><td align="right" style="text-align:right;direction:rtl">ימים בפועל או 30? <code>EndDate</code> כלול? איזה תעריף חל כשהמחיר משתנה באמצע חודש?</td><td align="right" style="text-align:right;direction:rtl">ימים בפועל, <code>EndDate</code> כלול, רק <code>BaseCare</code> יחסי ומתפצל בשינוי מחיר. לאישור.</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">5</td><td align="right" style="text-align:right;direction:rtl">מבנה <code>Data</code>, מחיר חסר, עיגול</td><td align="right" style="text-align:right;direction:rtl">ל-<code>Data</code> אין סכמה. אפס שקט יוביל לתשלום חסר. חפיפת תוקף. עיגול.</td><td align="right" style="text-align:right;direction:rtl">כל רכיב מצהיר <code>RequiredDataKeys</code>, מפתח חסר: <code>Rejected</code>. מחיר חסר: שגיאה ו-<code>Partial</code>. חפיפה: נדחית בטעינה. <code>decimal</code>, 2 ספרות, עיגול אחד לרכיב לחודש.</td></tr>
</tbody></table>

## 2. ארכיטקטורה

**מודולים** (הפרויקטים נקראים `PaymentEngine.<Module>`)
- `Domain`: מודלים בלתי-משתנים ו-`Result<T>`.
- `Abstractions`: החוזים (`IPaymentComponent`, `IReferenceDataSnapshot`).
- `Engine`: קלט, פיצול לחודשים, סדר הרצה, שגיאות, ו-snapshot בזיכרון. אינו מפנה ל-`Components`.
- `Components`: מחלקה לכל רכיב.
- `Tests`: בדיקות xUnit, שמשמשות גם כ-composition root.

**זרימת מידע.** ה-snapshot של מחירונים וחוקים נטען מראש, ללא I/O, והתוצאה שומרת את גרסתו. כל שורה נושאת `CalculationStep`: נוסחה, קלטים, מקור (מחירון או חוק, גרסה, תוקף), סכום גולמי וסכום מעוגל.

```mermaid
flowchart LR
  J["JSON event"] --> P["Parse + Validate"]
  P -- "invalid" --> R["Rejected + errors"]
  P --> S["MonthSplitter"]
  RD["Snapshot (pre-loaded)"] --> M
  REG["Registry: Layer + DependsOn"] --> M
  S --> M["Per month: Layer 1 -> 2 -> 3"]
  M --> C["Component.Calculate -> amount + trace"]
  C --> RND["Rounding + CalculationStep"]
  RND --> OUT["CalculationResult: lines, trace, errors, status"]
```

**שגיאות.** כשלים עסקיים עוברים דרך `Result<T>`. קלט לא תקין: `Rejected`. כשל ברכיב מדלג על התלויים בו, `Vat` לא רץ על בסיס חלקי, והאירוע הופך ל-`Partial`.

**למה רכיבי קוד ולא Rules Engine:** הלוגיקה בקוד מוטיפס ונבדק, ומה שמשתנה (מחירונים, אחוזים, מע"מ) בנתונים עם תוקף תאריכים. מוסיפים רכיב בלי לגעת בליבה.

## 3. חלופה מרכזית ואומדן

<table dir="rtl" align="right" style="direction:rtl;text-align:right;width:100%">
<thead><tr><th align="right" style="text-align:right;direction:rtl">קריטריון</th><th align="right" style="text-align:right;direction:rtl">A: שכבות קבועות</th><th align="right" style="text-align:right;direction:rtl">B: שכבה + <code>DependsOn</code> (נבחר)</th><th align="right" style="text-align:right;direction:rtl">C: גרף תלויות</th></tr></thead>
<tbody>
<tr><td align="right" style="text-align:right;direction:rtl">מטפל ב-ThirdPartyCap ← MunicipalityOffset</td><td align="right" style="text-align:right;direction:rtl">לא (סדר סמוי או נוסחה משוכפלת)</td><td align="right" style="text-align:right;direction:rtl">כן, מפורש ונבדק</td><td align="right" style="text-align:right;direction:rtl">כן</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">דילוג אוטומטי על תלויים בכשל</td><td align="right" style="text-align:right;direction:rtl">לא</td><td align="right" style="text-align:right;direction:rtl">כן</td><td align="right" style="text-align:right;direction:rtl">כן</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">שומר על 3 השכבות מהאפיון</td><td align="right" style="text-align:right;direction:rtl">כן</td><td align="right" style="text-align:right;direction:rtl">כן</td><td align="right" style="text-align:right;direction:rtl">לא</td></tr>
</tbody></table>

**החלטה: B.** שומרת על השפה העסקית והופכת את הסתירה היחידה למפורשת ונבדקת. מעבר ל-C בעתיד: הסרת `Layer` בלבד.

<table dir="rtl" align="right" style="direction:rtl;text-align:right;width:100%">
<thead><tr><th align="right" style="text-align:right;direction:rtl">אומדן, 3 מפתחים (שבועות-אדם)</th><th align="right" style="text-align:right;direction:rtl">ללא AI</th><th align="right" style="text-align:right;direction:rtl">עם כלי AI</th></tr></thead>
<tbody>
<tr><td align="right" style="text-align:right;direction:rtl">חוזים, ליבת המנוע, registry, מודל שגיאות</td><td align="right" style="text-align:right;direction:rtl">2</td><td align="right" style="text-align:right;direction:rtl">1.5</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">snapshot נתוני ייחוס: טעינה, ולידציה, גרסאות</td><td align="right" style="text-align:right;direction:rtl">2</td><td align="right" style="text-align:right;direction:rtl">1.5</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">5 רכיבים עם חוקים אמיתיים + עקבות</td><td align="right" style="text-align:right;direction:rtl">2.5</td><td align="right" style="text-align:right;direction:rtl">1.5</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">פירוק קלט, ולידציית מבנה <code>Data</code></td><td align="right" style="text-align:right;direction:rtl">1</td><td align="right" style="text-align:right;direction:rtl">0.5</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">תשתית בדיקות: golden files, גבולות, חישוב מחדש מתוך העקבות</td><td align="right" style="text-align:right;direction:rtl">2</td><td align="right" style="text-align:right;direction:rtl">1.5</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">CI, תיעוד, סבב הבהרות עם בעל המוצר</td><td align="right" style="text-align:right;direction:rtl">1</td><td align="right" style="text-align:right;direction:rtl">1</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">הקשחה לייצור: לוגים, ביצועים, אבטחה, סקירות קוד</td><td align="right" style="text-align:right;direction:rtl">1</td><td align="right" style="text-align:right;direction:rtl">0.5</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl">מרווח ביטחון (20%)</td><td align="right" style="text-align:right;direction:rtl">2</td><td align="right" style="text-align:right;direction:rtl">1.5</td></tr>
<tr><td align="right" style="text-align:right;direction:rtl"><strong>סה"כ</strong></td><td align="right" style="text-align:right;direction:rtl"><strong>12–14 שבועות-אדם ≈ 5–6 שבועות קלנדריים</strong></td><td align="right" style="text-align:right;direction:rtl"><strong>9–10 שבועות-אדם ≈ 4 שבועות קלנדריים</strong></td></tr>
</tbody></table>

כלי AI מקצרים כתיבה ובדיקות, לא את סבבי ההבהרה מול בעל המוצר (שורות 2–4), שהם הסיכון העיקרי. הנחות: 3 מפתחים עם כ-75% זמן פיתוח, ואישור בעל המוצר לשורות 2–4 בשבוע הראשון.

</div>
