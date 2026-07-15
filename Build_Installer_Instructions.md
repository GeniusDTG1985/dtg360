# DTG360 Installer Build Instructions

This document explains how to build the `SetupWizard.exe` with a drastically reduced size (~120 MB instead of ~1 GB).

## Why was it so big before?
Previously, the `DTG360` app was being published as a `SelfContained` AND `SingleFile` app (bundling the entire .NET runtime inside the exe), which made it ~980 MB. The SetupWizard then bundled that 980 MB zip file, and since the SetupWizard is *also* a self-contained app, it bundled a second copy of the .NET runtime, resulting in a ~1 GB installer.

## How the new build works
1. **Trimmed DTG360 Payload**: We modified `DTG360.csproj` to exclude heavy unused DLLs (AI/ML, WinUI Text Editor, debug DLLs). 
2. **Framework-Dependent Payload**: We publish the `DTG360` app as framework-dependent (`--self-contained false` or `false` in the script below) to avoid duplicating the .NET runtime.
3. **Smart Zipping**: We recursively zip the output but exclude all debug symbols (`.pdb`) and `.xml` doc files.
4. **Self-Contained SetupWizard**: We publish the SetupWizard as `SelfContained` so the user doesn't need to manually install the .NET runtime to run the installer, and the installer extracts the lightweight DTG360 app.

## Build Script (PowerShell)

To generate the optimized installer, open a PowerShell terminal in the project root (`F:\Projects\PMS\NewPrj`) and run the following commands sequentially:

```powershell
# 1. Clean previous SetupWizard artifacts
Remove-Item SetupWizard\Output\* -Force -ErrorAction Ignore

# 2. Publish DTG360 (Self-contained, but NOT single file to prevent the 1.8 GB WinUI bloat bug)
dotnet publish DTG360.csproj -c Release -r win-x64 -p:Platform=x64

# 3. Create a temporary staging directory for Zipping
$sourceDir = "bin\x64\Release\net9.0-windows10.0.26100.0\win-x64"
$stamp = Get-Date -Format 'yyyyMMddHHmmss'
$tempDir = "zip_stage_$stamp"
New-Item $tempDir -ItemType Directory -Force | Out-Null

# 4. Copy all files recursively from the correct publish output to the staging directory
Copy-Item "$sourceDir\*" -Destination $tempDir -Recurse

# 5. Remove unnecessary debug and XML files from the staging directory to shrink size
Get-ChildItem -Path $tempDir -Include *.pdb, *.xml -Recurse -File | Remove-Item -Force

# 6. Delete the old zip if it exists
Remove-Item publish_temp\DTG360.zip -ErrorAction Ignore

# 7. Compress the staging directory into the final DTG360.zip (~85 MB)
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path $tempDir).ProviderPath, (Join-Path (Get-Location) "publish_temp\DTG360.zip"), [System.IO.Compression.CompressionLevel]::Optimal, $false)

# 8. Clean up the staging directory
Remove-Item $tempDir -Recurse -Force -ErrorAction Ignore

# 9. Publish the SetupWizard (It will automatically embed the new DTG360.zip)
dotnet publish SetupWizard\SetupWizard.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true -o SetupWizard\Output

Write-Host "Build complete! Installer is located at: SetupWizard\Output\SetupWizard.exe"
```

## Note on Dependencies
If you add new NuGet packages or libraries to DTG360 in the future, you do not need to change this script. The script automatically bundles whatever `dotnet publish` outputs, minus the `.pdb` and `.xml` files.
