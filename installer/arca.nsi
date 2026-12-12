Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"

!define APPNAME "Arca"
!ifndef VERSION
  !define VERSION "1.0.0"
!endif
!ifndef OUTNAME
  !define OUTNAME "Arca-Instalador-${VERSION}.exe"
!endif
!define PUBLISHER "Arca"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Arca"

Name "${APPNAME}"
OutFile "${OUTNAME}"
InstallDir "$PROGRAMFILES64\Arca"
InstallDirRegKey HKLM "Software\Arca" "InstallDir"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
BrandingText "Arca ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Arca"
VIAddVersionKey "FileDescription" "Instalador do Arca"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "CompanyName" "${PUBLISHER}"
VIAddVersionKey "LegalCopyright" "Arca"

!define MUI_ICON "arca.ico"
!define MUI_UNICON "arca.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_FUNCTION LaunchArca
!define MUI_FINISHPAGE_RUN_TEXT "Abrir o Arca agora"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "O Arca precisa do Windows 64 bits."
    Abort
  ${EndIf}
  SetRegView 64
FunctionEnd

; abre pelo explorer, como usuário normal (o cofre é da conta de quem usa o PC)
Function LaunchArca
  Exec '"$WINDIR\explorer.exe" "$INSTDIR\Arca.exe"'
FunctionEnd

; atualização silenciosa (/S): abre o Arca de novo no fim
Function .onInstSuccess
  ${If} ${Silent}
    Exec '"$WINDIR\explorer.exe" "$INSTDIR\Arca.exe"'
  ${EndIf}
FunctionEnd

Function un.onInit
  SetRegView 64
FunctionEnd

Section "Arca" SecMain
  SectionIn RO
  nsExec::Exec 'taskkill /F /IM Arca.exe'
  Sleep 600

  ; .NET 10 Desktop Runtime
  FindFirst $0 $1 "$PROGRAMFILES64\dotnet\shared\Microsoft.WindowsDesktop.App\10.*"
  FindClose $0
  ${If} $1 == ""
    DetailPrint "Baixando o .NET 10 Desktop Runtime da Microsoft (cerca de 55 MB)..."
    nsExec::ExecToLog `powershell -NoProfile -ExecutionPolicy Bypass -Command "[Net.ServicePointManager]::SecurityProtocol=3072; $$ProgressPreference='SilentlyContinue'; Invoke-WebRequest -UseBasicParsing -Uri 'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe' -OutFile '$TEMP\arca-dotnet10.exe'"`
    Pop $2
    ${If} ${FileExists} "$TEMP\arca-dotnet10.exe"
      DetailPrint "Instalando o .NET 10 Desktop Runtime..."
      ExecWait '"$TEMP\arca-dotnet10.exe" /install /quiet /norestart' $3
      Delete "$TEMP\arca-dotnet10.exe"
    ${Else}
      MessageBox MB_ICONEXCLAMATION "Não consegui baixar o .NET 10 Desktop Runtime. Verifique a internet ou instale manualmente em: https://dotnet.microsoft.com/download/dotnet/10.0 (opção .NET Desktop Runtime x64)."
    ${EndIf}
  ${EndIf}

  SetOutPath "$INSTDIR"
  File "..\publish\Arca.exe"
  File "arca.ico"
  File "arca.png"
  File "arca-avisos.ps1"
  WriteUninstaller "$INSTDIR\Desinstalar Arca.exe"

  DetailPrint "Configurando os avisos de vencimento..."
  nsExec::ExecToLog 'powershell -NoProfile -ExecutionPolicy Bypass -File "$INSTDIR\arca-avisos.ps1" -Exe "$INSTDIR\Arca.exe"'
  Pop $2

  SetShellVarContext all
  CreateShortcut "$SMPROGRAMS\Arca.lnk" "$INSTDIR\Arca.exe" "" "$INSTDIR\Arca.exe" 0

  WriteRegStr HKLM "Software\Arca" "InstallDir" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayName" "Arca"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNINSTKEY}" "Publisher" "${PUBLISHER}"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\Arca.exe"
  WriteRegStr HKLM "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Desinstalar Arca.exe"'
  WriteRegStr HKLM "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Desinstalar Arca.exe" /S'
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "EstimatedSize" 4000
SectionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /F /IM Arca.exe'
  nsExec::Exec 'schtasks /delete /tn "Arca Avisos" /f'
  Sleep 600
  SetShellVarContext all
  Delete "$SMPROGRAMS\Arca.lnk"
  Delete "$INSTDIR\Arca.exe"
  Delete "$INSTDIR\arca.ico"
  Delete "$INSTDIR\arca.png"
  Delete "$INSTDIR\arca-avisos.ps1"
  Delete "$INSTDIR\Desinstalar Arca.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKLM "${UNINSTKEY}"
  DeleteRegKey HKLM "Software\Arca"
  ; o cofre só é apagado se a pessoa pedir
  SetShellVarContext current
  ${If} ${FileExists} "$LOCALAPPDATA\Arca\cofre.dat"
    MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Apagar também os documentos guardados no cofre?$\n$\nSe escolher Não, eles continuam no PC e voltam a aparecer se o Arca for instalado de novo." IDNO keep
    RMDir /r "$LOCALAPPDATA\Arca"
    keep:
  ${EndIf}
SectionEnd
