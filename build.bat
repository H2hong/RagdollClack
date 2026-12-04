@echo off
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set DIR=%~dp0

if not exist "%DIR%software" mkdir "%DIR%software"
if not exist "%DIR%data" mkdir "%DIR%data"

"%CSC%" /nologo /target:winexe /optimize+ /utf8output ^
    /win32icon:"%DIR%software\assets\tray_icon.ico" ^
    /win32manifest:"%DIR%software\src\app.manifest" ^
    /out:"%DIR%software\RagdollClack.exe" ^
    /r:"%WPF%\PresentationCore.dll" ^
    /r:"%WPF%\PresentationFramework.dll" ^
    /r:"%WPF%\WindowsBase.dll" ^
    /r:"%FX%\System.Xaml.dll" ^
    /r:"%FX%\System.Windows.Forms.dll" ^
    /r:"%FX%\System.Drawing.dll" ^
    /r:"%FX%\System.Web.Extensions.dll" ^
    /r:"%FX%\System.IO.Compression.dll" ^
    /r:"%FX%\System.IO.Compression.FileSystem.dll" ^
    "%DIR%software\src\Program.cs" "%DIR%software\src\KeyboardAudioEngine.cs" "%DIR%software\src\LiveTailMesh.cs" "%DIR%software\src\LiveHeadEarMesh.cs" "%DIR%software\src\SystemIntegration.cs" "%DIR%software\src\UpdateManager.cs" "%DIR%software\src\InputHooks.cs" "%DIR%software\src\SelftestRunner.cs" "%DIR%software\src\Packs.cs" "%DIR%software\src\PaletteWindow.cs" "%DIR%software\src\MenusAndDialogs.cs" "%DIR%software\src\ControlCenterTheme.cs" "%DIR%software\src\Gacha.cs" "%DIR%software\src\GachaRevealView.cs" "%DIR%software\src\AccessoryVariants.cs" "%DIR%software\src\CatCreator.cs" "%DIR%software\src\CatCreatorWindow.cs" "%DIR%software\src\WardrobeView.cs" "%DIR%software\src\KeyStats.cs"

if errorlevel 1 exit /b %errorlevel%

"%CSC%" /nologo /target:winexe /optimize+ /utf8output ^
    /win32icon:"%DIR%software\assets\tray_icon.ico" ^
    /win32manifest:"%DIR%software\src\app.manifest" ^
    /out:"%DIR%RagdollClack.exe" ^
    /r:"%FX%\System.Windows.Forms.dll" ^
    "%DIR%software\src\Launcher.cs"

if errorlevel 1 exit /b %errorlevel%
echo Build succeeded:
echo   Launcher : %DIR%RagdollClack.exe
echo   Main App : %DIR%software\RagdollClack.exe
