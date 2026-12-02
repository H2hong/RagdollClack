@echo off
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set DIR=%~dp0

if not exist "%DIR%software" mkdir "%DIR%software"
if not exist "%DIR%data" mkdir "%DIR%data"

"%CSC%" /nologo /target:winexe /optimize+ /utf8output ^
    /win32icon:"%DIR%software\assets\tray_icon.ico" ^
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
    "%DIR%src\Program.cs" "%DIR%src\SystemIntegration.cs" "%DIR%src\UpdateManager.cs" "%DIR%src\InputHooks.cs" "%DIR%src\SelftestRunner.cs" "%DIR%src\Packs.cs" "%DIR%src\PaletteWindow.cs" "%DIR%src\MenusAndDialogs.cs" "%DIR%src\ControlCenterTheme.cs" "%DIR%src\Gacha.cs" "%DIR%src\GachaRevealView.cs" "%DIR%src\AccessoryVariants.cs" "%DIR%src\CatCreator.cs" "%DIR%src\CatCreatorWindow.cs" "%DIR%src\WardrobeView.cs" "%DIR%src\KeyStats.cs"

if errorlevel 1 exit /b %errorlevel%

"%CSC%" /nologo /target:winexe /optimize+ /utf8output ^
    /win32icon:"%DIR%software\assets\tray_icon.ico" ^
    /out:"%DIR%RagdollClack.exe" ^
    /r:"%FX%\System.Windows.Forms.dll" ^
    "%DIR%src\Launcher.cs"

if errorlevel 1 exit /b %errorlevel%
echo Build succeeded:
echo   Launcher : %DIR%RagdollClack.exe
echo   Main App : %DIR%software\RagdollClack.exe
