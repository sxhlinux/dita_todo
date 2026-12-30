; ---------------------------------------------------------------------------
; 滴答待办 (TickTickLite) - single-file Windows installer
; Built with NSIS 3.11 (Modern UI 2, Unicode, LZMA solid compression)
;
; Build from the ticktick-lite folder:
;   makensis installer\TickTickLite.nsi
; Output:
;   ..\dist\TickTickLite-Setup-1.6.0.exe
; ---------------------------------------------------------------------------

Unicode True
ManifestDPIAware true

!include "MUI2.nsh"

!define APP_NAME "滴答待办"
!define APP_VERSION "1.6.0"
!define APP_PUBLISHER "TickTickLite"
!define APP_EXE "TickTickLite.exe"
!define APP_REG_KEY "TickTickLite"
!define UNINSTALL_REG_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\TickTickLite"
!define SOURCE_DIR "..\..\dist\TickTickLite-win-x64"
!define OUT_DIR "..\..\dist"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "${OUT_DIR}\TickTickLite-Setup-${APP_VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\TickTickLite"
InstallDirRegKey HKCU "Software\${APP_REG_KEY}" "InstallDir"
RequestExecutionLevel user
BrandingText "${APP_NAME} · 简易版 ${APP_VERSION}"
ShowInstDetails nevershow
ShowUninstDetails nevershow
SetCompressor /SOLID lzma
SetCompressorDictSize 64
SetDatablockOptimize on
CRCCheck on

Icon "..\Assets\app.ico"
VIProductVersion "1.6.0.0"
VIAddVersionKey /LANG=2052 "ProductName" "${APP_NAME}"
VIAddVersionKey /LANG=2052 "FileDescription" "${APP_NAME} 安装程序"
VIAddVersionKey /LANG=2052 "FileVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=2052 "ProductVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=2052 "CompanyName" "${APP_PUBLISHER}"
VIAddVersionKey /LANG=2052 "LegalCopyright" "Copyright © 2026 TickTickLite"
VIAddVersionKey /LANG=2052 "OriginalFilename" "TickTickLite-Setup-${APP_VERSION}.exe"

; ----------------------------- Modern UI 2 ---------------------------------
!define MUI_ABORTWARNING
!define MUI_ICON "..\Assets\app.ico"
!define MUI_UNICON "..\Assets\app.ico"
!define MUI_WELCOMEPAGE_TITLE "欢迎安装 ${APP_NAME}"
!define MUI_WELCOMEPAGE_TEXT "本程序将把「滴答待办 ${APP_VERSION}」安装到您的电脑。$\r$\n$\r$\n这是一个 Windows 原生待办应用，安装包已内置 SQLite 数据库及运行所需组件，无需另外安装 .NET、Windows App SDK 或 SQLite。$\r$\n$\r$\n点击「下一步」继续。"
!define MUI_FINISHPAGE_TITLE "${APP_NAME}已安装完成"
!define MUI_FINISHPAGE_TEXT "「滴答待办 ${APP_VERSION}」已成功安装到您的电脑。$\r$\n$\r$\n点击「完成」关闭安装程序。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "运行 ${APP_NAME}"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"

; ----------------------------- Install -------------------------------------
Section "滴答待办" SecMain
    SectionIn RO
    SetShellVarContext current

    ; The app saves every change immediately, so closing a running copy is safe.
    nsExec::ExecToLog 'taskkill /IM ${APP_EXE} /F'
    Sleep 1200

    SetOutPath "$INSTDIR"
    SetOverwrite on
    ; Include the complete self-contained publish output (including e_sqlite3.dll
    ; and the other Microsoft.Data.Sqlite / SQLitePCLRaw DLLs); skip debug symbols.
    File /r /x TickTickLite.pdb "${SOURCE_DIR}\*.*"

    WriteUninstaller "$INSTDIR\uninstall.exe"

    ; Start Menu folder and shortcuts
    CreateDirectory "$SMPROGRAMS\滴答待办"
    CreateShortcut "$SMPROGRAMS\滴答待办\滴答待办.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
    CreateShortcut "$SMPROGRAMS\滴答待办\卸载 滴答待办.lnk" "$INSTDIR\uninstall.exe"
    ; Desktop shortcut
    CreateShortcut "$DESKTOP\滴答待办.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0

    ; Per-user installation metadata (visible in Windows Settings > Installed apps)
    WriteRegStr HKCU "Software\${APP_REG_KEY}" "InstallDir" "$INSTDIR"
    WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayName" "${APP_NAME} (TickTickLite)"
    WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayVersion" "${APP_VERSION}"
    WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "Publisher" "${APP_PUBLISHER}"
    WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE},0"
    WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
    WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
    WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "Comments" "滴答清单风格的 Windows 原生简易待办应用（内置 SQLite）"
    WriteRegDWORD HKCU "${UNINSTALL_REG_KEY}" "NoModify" 1
    WriteRegDWORD HKCU "${UNINSTALL_REG_KEY}" "NoRepair" 1
    WriteRegDWORD HKCU "${UNINSTALL_REG_KEY}" "EstimatedSize" 221900
SectionEnd

; ----------------------------- Uninstall -----------------------------------
Section "Uninstall"
    SetShellVarContext current

    nsExec::ExecToLog 'taskkill /IM ${APP_EXE} /F'
    Sleep 1200

    Delete "$DESKTOP\滴答待办.lnk"
    Delete "$SMPROGRAMS\滴答待办\滴答待办.lnk"
    Delete "$SMPROGRAMS\滴答待办\卸载 滴答待办.lnk"
    RMDir "$SMPROGRAMS\滴答待办"

    RMDir /r "$INSTDIR"

    DeleteRegKey HKCU "${UNINSTALL_REG_KEY}"
    DeleteRegKey HKCU "Software\${APP_REG_KEY}"
    ; Task data in %LOCALAPPDATA%\TickTickLite\tasks.db is intentionally kept.
SectionEnd
