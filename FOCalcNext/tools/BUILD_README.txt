===================================================================
  Полная сборка FOLauncher (v1.6) со встроенным FOCalcNext 2.0
===================================================================

Требования:
- Windows x64
- .NET 8 SDK (для сборки FOCalcNext; на ПК запуска достаточно .NET 8 Desktop Runtime)
- .NET Framework 4.0 / 4.x (csc.exe уже входит в Windows: %WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe)

Как собрать:
1. Распакуйте весь архив в любую папку (например, C:\Build\AWTD).
2. Запустите файл build_all.bat.

Что делает build_all.bat:
1. Очищает старые папки dist, dist_calc и старый FOLauncher\FOCalcNext.exe.
2. Собирает калькулятор FOCalcNext 2.0 в один exe-файл без зависимостей среды (win-x64, framework-dependent) в папку dist_calc\FOCalcNext.exe и копирует его в FOLauncher\FOCalcNext.exe.
3. Компилирует лаунчер FOLauncher\PipBoy.cs в dist\FOLauncher.exe со встроенными ресурсами abomb.ico, bg.jpg и свежесобранным FOCalcNext.exe.
4. Копирует strings.xml и папки модов (FI, KK, LS, PE, RD, WL) в dist\, а также (при наличии исходников TLAQuests\FOnlineQuestViewer) пересобирает FOnlineTLAQuestViewer.exe в dist\LS\.

Результат:
- dist\FOLauncher.exe — готовый лаунчер со встроенным калькулятором (отдельный FOCalcNext.exe рядом не кладётся, чтобы использовался встроенный).
- dist_calc\FOCalcNext.exe — отдельный exe-файл калькулятора (при необходимости его можно положить рядом с лаунчером или обновить без перекомпиляции).
- dist\LS\FOnlineTLAQuestViewer.exe — утилита просмотра квестов FOnline SDK.
===================================================================
