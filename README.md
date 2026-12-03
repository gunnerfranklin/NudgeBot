# Nudge Bot

Windows desktop reminder app built with .NET 8 Windows Forms.

## Run
1. Install the .NET 8 SDK for Windows.
2. Open PowerShell in this folder.
3. Run `dotnet clean` then `dotnet run`.

## Build standalone executable
`dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true`

The app stores settings and tasks in `%AppData%\\NudgeBot\\settings.json`.

This update fixes mismatched container backgrounds: ordinary layout panels now inherit their parent surface, while intentional content cards retain their card surface.
