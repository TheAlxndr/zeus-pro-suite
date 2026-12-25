; Zeus Pro Suite - instalador (ZeusPro + Equalizer APO x64 1.4.2)
; Gerado com NSIS 3.x

!include "MUI2.nsh"

Name "Zeus Pro Suite"
OutFile "ZeusProSuite-Setup-1.2.0.exe"
InstallDir "$PROGRAMFILES64\ZeusPro"
InstallDirRegKey HKLM "Software\ZeusProSuite" "Install_Dir"
RequestExecutionLevel admin
SetCompressor /SOLID lzma

!define EQ_URL "https://sourceforge.net/projects/equalizerapo/files/1.4.2/EqualizerAPO-x64-1.4.2.exe/download"
!define EQ_FILE "EqualizerAPO-x64-1.4.2.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ZeusProSuite"

!define MUI_ABORTWARNING
!define MUI_ICON "payload\ZeusPro.ico"
!define MUI_UNICON "payload\ZeusPro.ico"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "payload\LEIA-ME.txt"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\ZeusPro.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir o Zeus Pro agora"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "PortugueseBR"

Section "Zeus Pro (programa principal)" SecApp
  SectionIn RO
  SetOutPath "$INSTDIR"
  File "payload\ZeusPro.exe"
  File "payload\ZeusPro.ico"
  File "payload\LEIA-ME.txt"
  IfFileExists "$INSTDIR\zeus.ini" skip_ini
    File "payload\zeus.ini"
  skip_ini:

  CreateDirectory "$SMPROGRAMS\Zeus Pro"
  CreateShortcut "$SMPROGRAMS\Zeus Pro\Zeus Pro.lnk" "$INSTDIR\ZeusPro.exe" "" "$INSTDIR\ZeusPro.ico"
  CreateShortcut "$SMPROGRAMS\Zeus Pro\Desinstalar.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\Zeus Pro.lnk" "$INSTDIR\ZeusPro.exe" "" "$INSTDIR\ZeusPro.ico"

  WriteRegStr HKLM "Software\ZeusProSuite" "Install_Dir" "$INSTDIR"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayName" "Zeus Pro Suite (não oficial)"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\ZeusPro.ico"
  WriteRegStr HKLM "${UNINST_KEY}" "Publisher" "Claude e SlimShady-Fan"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayVersion" "1.2.0"
  WriteRegStr HKLM "${UNINST_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKLM "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINST_KEY}" "NoRepair" 1
  WriteUninstaller "$INSTDIR\Uninstall.exe"
SectionEnd

Section "Equalizer APO x64 1.4.2 (equalizador do sistema)" SecEQ
  IfFileExists "$PROGRAMFILES64\EqualizerAPO\Configurator.exe" already_installed 0

  SetOutPath "$INSTDIR"
  File "payload\download.ps1"
  DetailPrint "Baixando Equalizer APO x64 1.4.2 (site oficial, sourceforge.net)..."
  ExecWait '"powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "$INSTDIR\download.ps1" -Url "${EQ_URL}" -Out "$TEMP\${EQ_FILE}"' $0

  IfFileExists "$TEMP\${EQ_FILE}" 0 eq_fail
    DetailPrint "Abrindo o instalador do Equalizer APO. Marque o seu fone/headset na lista de dispositivos quando pedir."
    ExecWait '"$TEMP\${EQ_FILE}"'
    Delete "$TEMP\${EQ_FILE}"
    Goto eq_done
  eq_fail:
    MessageBox MB_OK|MB_ICONEXCLAMATION "Não consegui baixar o Equalizer APO automaticamente (sem internet ou site fora do ar).$\r$\nBaixe manualmente em:$\r$\nhttps://sourceforge.net/projects/equalizerapo/files/1.4.2/EqualizerAPO-x64-1.4.2.exe/download"
    Goto eq_done
  already_installed:
    DetailPrint "Equalizer APO já está instalado, pulando esta etapa."
  eq_done:
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecApp} "O programa Zeus Pro: atalhos, volume, microfone, modos e equalizador do fone."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecEQ} "Necessário para o equalizador funcionar. Baixa o instalador oficial do site do projeto (sourceforge.net) e abre para você escolher o seu dispositivo de som."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  Delete "$INSTDIR\ZeusPro.exe"
  Delete "$INSTDIR\ZeusPro.ico"
  Delete "$INSTDIR\LEIA-ME.txt"
  Delete "$INSTDIR\download.ps1"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\Zeus Pro\Zeus Pro.lnk"
  Delete "$SMPROGRAMS\Zeus Pro\Desinstalar.lnk"
  RMDir "$SMPROGRAMS\Zeus Pro"
  Delete "$DESKTOP\Zeus Pro.lnk"
  DeleteRegKey HKLM "${UNINST_KEY}"
  DeleteRegKey HKLM "Software\ZeusProSuite"
  MessageBox MB_OK|MB_ICONINFORMATION "Zeus Pro foi removido. O Equalizer APO não é desinstalado por aqui: remova-o em Configurações > Aplicativos, se quiser."
SectionEnd
