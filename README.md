# Staatsblad Extractor

[![Download voor Windows](https://img.shields.io/badge/DOWNLOAD_VOOR_WINDOWS-22863A?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/jurinfo-eric/StaatsbladExtractor/releases/latest/download/StaatsbladExtractor.exe)

**Gratis · Versie 1.0.1 · Windows 64-bit**

Een Nederlandstalig Windows-programma om op basis van een titel één akte uit een pdf van het Belgisch Staatsblad te halen en als afzonderlijke pdf te bewaren.

## Download en installatie

Klik op de groene downloadknop bovenaan deze pagina om StaatsbladExtractor.exe te downloaden. Bewaar het bestand op je computer en dubbelklik erop om het programma te starten.

Het programma is geschikt voor Windows 64-bit. Er is geen afzonderlijke .NET-installatie vereist bij gebruik van de zelfstandige versie.

## Gebruik

1. Kies een pdf van het Belgisch Staatsblad of sleep die naar het venster.
2. Typ of plak de titel, enkele kenmerkende woorden, de Franse titel of het nummer van de akte.
3. Selecteer de juiste treffer.
4. Klik op **Akte opslaan als nieuwe pdf...** en kies een bestandsnaam.
5. Vergelijk het resultaat met de oorspronkelijke publicatie.

Het programma behoudt de oorspronkelijke opmaak, talen en bijlagen van de herkende akte. Gescande pdf's zonder leesbare tekst worden niet ondersteund. Losse wettelijke bekendmakingen achteraan worden niet afzonderlijk herkend.

## Privacy en betrouwbaarheid

Volgens de bijgeleverde disclaimer gebeurt de verwerking lokaal, zonder internetverbinding of verzending van gegevens. De oorspronkelijke pdf wordt niet gewijzigd. Het programma bewaart uw akkoord in `%LOCALAPPDATA%\StaatsbladExtractor\akkoord.txt`.

Dit is geen officiële overheidstoepassing. Automatische afbakening kan fouten bevatten. Alleen de officiële publicatie is authentiek. Het programma geeft geen juridisch advies. Zie de [volledige disclaimer](Teksten/Disclaimer.txt) en [handleiding](Teksten/Handleiding.txt).

## Zelf bouwen

Installeer op Windows de [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). Download de broncode, pak deze uit en dubbelklik op `make_exe.BAT`. Internet is nodig om de afhankelijkheden te downloaden. Het uitvoerbare bestand verschijnt in de map `exe`.

Of voer vanuit de projectmap uit:

```powershell
dotnet publish StaatsbladExtractor.csproj -c Release -r win-x64 --self-contained true -p:DotNetVersie=10 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o exe
```

## Licenties

De licenties van PdfPig, PDFsharp en Microsoft-onderdelen staan in [Licenties](Licenties/). De bestaande disclaimer staat in [Teksten/Disclaimer.txt](Teksten/Disclaimer.txt). Voor de eigen broncode is nog geen afzonderlijke open-sourcelicentie opgegeven. De licenties van externe bibliotheken zijn niet automatisch van toepassing op de eigen broncode.

Versie van de aangeleverde broncode: **1.0.1**.
