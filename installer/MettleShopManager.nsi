; Mettle Shop Manager installer (NSIS). Build:
;   makensis -DVERSION=0.37.0 -DSRC=/path/to/publish-win -DOUT=/path/to/MettleShopManager-Setup-v0.37.0.exe MettleShopManager.nsi
; Installs for the current Windows user only (no admin rights needed) into
; %LocalAppData%\Programs\Mettle Shop Manager (an existing install is updated where it is), with Start menu and desktop shortcuts and an
; uninstaller (Settings > Apps). Running a newer Setup over an install updates it.
; Data (database, files, backups) lives in %AppData%\MettleShopManager or the shared folder and is
; never touched by installing, updating or uninstalling.

Unicode true
!ifndef VERSION
  !define VERSION "0.0.0"
!endif
!ifndef SRC
  !define SRC "publish-win"
!endif
!ifndef OUT
  !define OUT "MettleShopManager-Setup.exe"
!endif

!define APPNAME "Mettle Shop Manager"
!define OLDNAME "Mettle Shop Manager"   ; the program's earlier name (old shortcuts are replaced)
!define EXE "MettleShopManager.exe"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MettleShopManager"

Name "${APPNAME}"
OutFile "${OUT}"
InstallDir "$LOCALAPPDATA\Programs\${APPNAME}"
InstallDirRegKey HKCU "${UNINSTKEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${APPNAME}"
VIAddVersionKey "FileDescription" "${APPNAME} Setup"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" ""

!include "MUI2.nsh"
!include "LogicLib.nsh"
!ifdef ICON
  !define MUI_ICON "${ICON}"
  !define MUI_UNICON "${ICON}"
!endif
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Start ${APPNAME}"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

; The program must be closed before its files can be replaced.
!macro CloseApp
  nsExec::Exec 'cmd /c tasklist /FI "IMAGENAME eq ${EXE}" | find /I "${EXE}"'
  Pop $0
  ${If} $0 == 0
    MessageBox MB_OKCANCEL|MB_ICONEXCLAMATION "${APPNAME} is running. Save your work and close it, then click OK." IDOK +2
    Abort
    nsExec::Exec 'cmd /c tasklist /FI "IMAGENAME eq ${EXE}" | find /I "${EXE}"'
    Pop $0
    ${If} $0 == 0
      MessageBox MB_OK|MB_ICONSTOP "${APPNAME} is still running. Close it and run Setup again."
      Abort
    ${EndIf}
  ${EndIf}
!macroend

Section "${APPNAME}" SecMain
  SectionIn RO
  !insertmacro CloseApp
  SetOutPath "$INSTDIR"
  File /r "${SRC}\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  ; Shortcuts use their own icon file, so Windows' icon cache can't keep showing an old icon.
  !ifdef ICON
    File "/oname=${APPNAME}.ico" "${ICON}"
  !endif
  Delete "$SMPROGRAMS\${OLDNAME}.lnk"
  Delete "$DESKTOP\${OLDNAME}.lnk"
  CreateShortCut "$SMPROGRAMS\${APPNAME}.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${APPNAME}.ico" 0
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\${APPNAME}.ico"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
SectionEnd

Section "Desktop shortcut" SecDesktop
  CreateShortCut "$DESKTOP\${APPNAME}.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${APPNAME}.ico" 0
SectionEnd

Section "Uninstall"
  !insertmacro CloseApp
  Delete "$SMPROGRAMS\${APPNAME}.lnk"
  Delete "$DESKTOP\${APPNAME}.lnk"
  Delete "$SMPROGRAMS\${OLDNAME}.lnk"
  Delete "$DESKTOP\${OLDNAME}.lnk"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTKEY}"
  MessageBox MB_OK "${APPNAME} was removed. Your data (database, files and backups) was kept."
SectionEnd
