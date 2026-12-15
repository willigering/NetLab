; NetLab – Installer pro Benutzer. Deinstallation löscht %AppData%\NetLab nicht.
Unicode true
ManifestDPIAware true
SetCompressor /SOLID lzma
RequestExecutionLevel user

!ifndef VERSION
  !define VERSION "0.4.1"
!endif
!ifndef SRC
  !error "SRC fehlt"
!endif
!ifndef OUT
  !error "OUT fehlt"
!endif

!define APPNAME "NetLab"
!define FIRMA "Gering Digital"
!define AUTOR "Willi Gering"
!define EXE "NetLab.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\NetLab"
!define APP_KEY "Software\Gering Digital\NetLab"

!include "MUI2.nsh"

Name "${APPNAME} ${VERSION}"
Caption "${APPNAME} ${VERSION} – Setup"
OutFile "${OUT}"
InstallDir "$LOCALAPPDATA\Programs\NetLab"
InstallDirRegKey HKCU "${APP_KEY}" "InstallDir"
BrandingText "${APPNAME} ${VERSION} · ${FIRMA}"
ShowInstDetails nevershow
ShowUninstDetails nevershow

VIProductVersion "${VERSION}.0"
VIFileVersion "${VERSION}.0"
VIAddVersionKey /LANG=1031 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1031 "ProductName" "${APPNAME}"
VIAddVersionKey /LANG=1031 "CompanyName" "${FIRMA}"
VIAddVersionKey /LANG=1031 "FileDescription" "${APPNAME} ${VERSION} Setup"
VIAddVersionKey /LANG=1031 "LegalCopyright" "Copyright (c) 2026 ${AUTOR}, ${FIRMA}"

!define MUI_ICON "${SRC}\netlab.ico"
!define MUI_UNICON "${SRC}\netlab.ico"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "NetLab starten"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "German"

Section "NetLab" SecApp
  SectionIn RO
  SetOutPath "$INSTDIR"
  File "${SRC}\NetLab.exe"
  File "${SRC}\netlab.ico"
  File "${SRC}\Versionshinweise.txt"
  File "${SRC}\LICENSE"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\NetLab.lnk" "$INSTDIR\${EXE}"
  CreateShortcut "$DESKTOP\NetLab.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "NetLab – Die interaktive Netzwerkwerkstatt"
  WriteRegStr HKCU "${APP_KEY}" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "${APPNAME} ${VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "Publisher" "${AUTOR}, ${FIRMA}"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" "$INSTDIR\Uninstall.exe"
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  Delete "$INSTDIR\${EXE}"
  Delete "$INSTDIR\netlab.ico"
  Delete "$INSTDIR\Versionshinweise.txt"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\NetLab.lnk"
  Delete "$DESKTOP\NetLab.lnk"
  DeleteRegKey HKCU "${UNINST_KEY}"
  DeleteRegKey HKCU "${APP_KEY}"
  DeleteRegKey /ifempty HKCU "Software\Gering Digital"
  ; %AppData%\NetLab bleibt absichtlich erhalten.
SectionEnd
