# Зеркало окна для стримов в Telegram

[![build](https://github.com/DmitryLegend/tg-window-mirror/actions/workflows/build.yml/badge.svg)](https://github.com/DmitryLegend/tg-window-mirror/actions/workflows/build.yml)

Маленькое приложение для Windows: выбираешь любое окно (Telegram Web App, браузер, Telegram Desktop) — оно показывается в отдельном окне-зеркале. Это окно можно расшарить в стриме или видеочате Telegram.

Готовый exe (Windows x64) можно скачать в [Releases → latest](https://github.com/DmitryLegend/tg-window-mirror/releases/latest) — он обновляется автоматически при каждом пуше в `main`.

## Возможности

- Живое зеркало любого окна на весь экран, пропорции сохраняются.
- Сквозные клики: мышь проходит через зеркало, можно играть в мини-апп прямо под ним (закрыть: Ctrl+Alt+Q).
- Чат по ссылке поверх зеркала справа, как у твич-стримеров.
- Пресеты окон F1–F9: F1–F9 переключает пресет, Shift+F1–F9 запоминает выбранное окно. В зеркале F1–F9 переключают источник на лету.
- Кроп области источника: протяни мышью по зеркалу, двойной клик — сброс.
- Умная заглушка вместо чёрного экрана: если источник закрылся или свернулся, зеркало сообщает об этом и само переключается на пресет.
- Подсветка кликов (риплы) — по желанию.
- Снапшот зеркала: Ctrl+Alt+S — PNG в «Изображения», путь копируется в буфер.
- Тёмный Material Design 3, акриловое стекло, волновая линия прогресса.
- Настройки запоминаются между запусками.

## Что нужно

- Windows 10 или 11
- .NET SDK 8+ (только для сборки): https://dotnet.microsoft.com/download

## Запуск

В PowerShell в этой папке:

    dotnet run

## Собрать exe (без установки .NET на другом ПК)

    dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

Готовый exe появится в `bin\Release\net8.0-windows\win-x64\publish\`.

## Как пользоваться

1. Открой окно, которое хочешь показать (например, Telegram Web App).
2. В приложении выбери его в списке и нажми «Показать» (или двойной клик).
3. Откроется окно-зеркало на том мониторе, где находится главное окно приложения.
4. В Telegram запусти стрим/видеочат и покажи экран с зеркалом.

- Esc в окне-зеркале закрывает его.
- «Поверх всех окон» держит зеркало сверху остальных окон.
- «Клики сквозные»: мышь проходит через зеркало. Закрыть в этом режиме: Ctrl+Alt+Q.

## Если не собирается

Если у тебя установлен только .NET 10, замени в `TgWindowMirror.csproj` строку
`<TargetFramework>net8.0-windows</TargetFramework>` на `<TargetFramework>net10.0-windows</TargetFramework>`.

## Лицензия

MIT, см. [LICENSE](LICENSE).
