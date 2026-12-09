# Зеркало окна для стримов в Telegram

[![build](https://github.com/DmitryLegend/tg-window-mirror/actions/workflows/build.yml/badge.svg)](https://github.com/DmitryLegend/tg-window-mirror/actions/workflows/build.yml)

Маленькое приложение для Windows: выбираешь любое окно (Telegram Web App, браузер, Telegram Desktop) — оно показывается в отдельном окне-зеркале. Это окно можно расшарить в стриме или видеочате Telegram.

Готовый exe (Windows x64) можно скачать в [Releases → latest](https://github.com/DmitryLegend/tg-window-mirror/releases/latest) — он обновляется автоматически при каждом пуше в `main`.

## Что нужно

- Windows 10 или 11
- .NET SDK 8+ (только для сборки): https://dotnet.microsoft.com/download

## Запуск

В PowerShell в этой папке:

    dotnet run

## Собрать exe (без установки .NET на другом ПК)

    dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

Готовый exe появится в `bin\Release\net8.0-windows\win-x64\publish\`.

## Как пользоваться

1. Открой окно, которое хочешь показать (например, Telegram Web App).
2. В приложении выбери его в списке и нажми «Показать» (или двойной клик).
3. Откроется окно-зеркало на том мониторе, где находится главное окно приложения. Оно уже развёрнуто на весь экран, при желании можешь уменьшить.
4. В Telegram запусти стрим/видеочат и покажи экран с зеркалом.

- Esc в окне-зеркале закрывает его.
- «Поверх всех окон» держит зеркало сверху остальных окон.
- «Клики сквозные»: мышь проходит через зеркало, и можно играть/кликать в исходном окне прямо под ним. Закрыть зеркало в этом режиме: Ctrl+Alt+Q.
- Если не нужны сквозные клики, просто убери «Поверх всех окон» и положи зеркало рядом или на второй монитор.

## Если не собирается

Если у тебя установлен только .NET 10, замени в `TgWindowMirror.csproj` строку
`<TargetFramework>net8.0-windows</TargetFramework>` на `<TargetFramework>net10.0-windows</TargetFramework>`.

## Лицензия

MIT, см. [LICENSE](LICENSE).
