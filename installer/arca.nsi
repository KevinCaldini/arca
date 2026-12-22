Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"

!define APPNAME "Arca"
!ifndef VERSION
  !define VERSION "1.0.1"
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
    ; pasta que só administrador altera, para o arquivo não ser trocado entre a conferência e a execução
    StrCpy $4 "$PROGRAMFILES64\Arca\_runtime"
    RMDir /r "$4"
    CreateDirectory "$4"
    nsExec::ExecToLog `"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command "[Net.ServicePointManager]::SecurityProtocol=3072; $$ProgressPreference='SilentlyContinue'; Invoke-WebRequest -UseBasicParsing -Uri 'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe' -OutFile '$4\dotnet10.exe'"`
    Pop $2
    ${If} ${FileExists} "$4\dotnet10.exe"
      ; só roda se a assinatura digital for válida e da Microsoft
      nsExec::ExecToLog `"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command "$$s=Get-AuthenticodeSignature -LiteralPath '$4\dotnet10.exe'; if($$s.Status -eq 'Valid' -and $$s.SignerCertificate.Subject -match 'O=Microsoft Corporation,'){exit 0}else{exit 1}"`
      Pop $2
      ${If} $2 == "0"
        DetailPrint "Instalando o .NET 10 Desktop Runtime..."
        ExecWait '"$4\dotnet10.exe" /install /quiet /norestart' $3
      ${Else}
        DetailPrint "O arquivo baixado não tem a assinatura da Microsoft. Não foi executado."
        MessageBox MB_ICONEXCLAMATION "O .NET 10 Desktop Runtime baixado não tem a assinatura digital da Microsoft, então não foi instalado. Instale manualmente em: https://dotnet.microsoft.com/download/dotnet/10.0 (opção .NET Desktop Runtime x64)." /SD IDOK
      ${EndIf}
      RMDir /r "$4"
      RMDir "$PROGRAMFILES64\Arca"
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
  RMDir /r "$LOCALAPPDATA\Arca-atualizacao"
  ${If} ${FileExists} "$LOCALAPPDATA\Arca\cofre.dat"
    MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Apagar também os documentos guardados no cofre?$\n$\nSe escolher Não, eles continuam no PC e voltam a aparecer se o Arca for instalado de novo." IDNO keep
    RMDir /r "$LOCALAPPDATA\Arca"
    keep:
  ${EndIf}
SectionEnd
