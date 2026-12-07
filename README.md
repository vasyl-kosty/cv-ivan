# CV-Ivan

Windows desktop app: paste styled resume text and export a Francisco-style PDF.

Open this `cvivan` folder in Cursor / Visual Studio / VS Code.

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

## Run

```bash
dotnet restore
dotnet run
```

## Build Windows exe

```bash
dotnet publish -c Release -r win-x64 --self-contained true -o ./publish/win-x64
```

## Use

1. Copy styled text from Word, Google Docs, or a browser.
2. Press **Ctrl+V** or click **Paste styled text**.
3. Choose an output folder.
4. Click **Generate PDF**.
