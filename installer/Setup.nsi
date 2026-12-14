Unicode true
RequestExecutionLevel user
ManifestDPIAware true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!define REGKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ZhiHuoWorkshop"

Name "枝火 · 前端工坊"
Caption "枝火 ${VERSION}"
OutFile "${DELIVERY}"
InstallDir "$LOCALAPPDATA\Programs\ZhiHuo"
Icon "${WORKSHOP_ICON}"
UninstallIcon "${WORKSHOP_ICON}"
SetCompressor /SOLID lzma
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "枝火 · 前端工坊"
VIAddVersionKey "FileDescription" "枝火桌面安装程序"
VIAddVersionKey "FileVersion" "${VERSION}.0"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "枝火"

!define MUI_WELCOMEPAGE_TITLE "安装或升级枝火 ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "用 JavaScript 写一张交互清单，或做一个视频章节生成器。旧版的进度和草稿会继续使用。$\r$\n$\r$\n从桌面或开始菜单打开时，枝火会同步本机目录里经签名的新版。可在「版本与更新」中关闭。无需管理员权限，也不联网。"
!define MUI_PAGE_CUSTOMFUNCTION_SHOW WelcomeShow
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "枝火已就绪"
!define MUI_FINISHPAGE_TEXT "从桌面打开「枝火」，在「我的项目」里继续写代码或试用作品。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\ZhiHuo.exe"
!define MUI_FINISHPAGE_RUN_TEXT "打开枝火"
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "卸载当前账户的枝火。练习进度和草稿会保留。"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Function WelcomeShow
    GetDlgItem $0 $HWNDPARENT 1
    SendMessage $0 ${WM_SETTEXT} 0 "STR:安装 / 升级"
FunctionEnd

Section
    SetShellVarContext current
    SetRegView 64
    SetErrorLevel 1
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File /oname=InstallFile.exe "${HELPER}"
    File /oname=ZhiHuo.exe "${WORKSHOP}"
    StrCpy $1 "未能写入程序。请确认安装目录可用，然后重试。"
retry:
    ClearErrors
    ExecWait '"$PLUGINSDIR\InstallFile.exe" "$PLUGINSDIR\ZhiHuo.exe" "$INSTDIR\ZhiHuo.exe" "${SHA256}"' $0
    IfErrors failed
    ${If} $0 == 3
        MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "请先关闭正在使用的枝火窗口，再点「重试」继续升级。" /SD IDCANCEL IDRETRY retry
        StrCpy $1 "枝火仍在运行。关闭窗口后可以重新打开安装包。"
        Goto failed
    ${ElseIf} $0 == 4
        StrCpy $1 "这台电脑已经安装了更高版本的枝火。"
        Goto failed
    ${ElseIf} $0 == 5
        StrCpy $1 "另一个枝火安装窗口正在运行。请等待它结束。"
        Goto failed
    ${ElseIf} $0 == 2
        StrCpy $1 "安装包中的程序未能通过完整性检查。请重新获取安装包。"
        Goto failed
    ${ElseIf} $0 != 0
        Goto failed
    ${EndIf}
    SetOutPath "$INSTDIR"
    ClearErrors
    File /oname=ZhiHuoStart.exe "${LOCAL_LAUNCHER}"
    IfErrors failed
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    ${If} ${FileExists} "$EXEDIR\courses\javascript-text.json"
        FileOpen $2 "$INSTDIR\course-source.new" w
        IfErrors failed
        FileWriteWord $2 0xFEFF
        FileWriteUTF16LE $2 "$EXEDIR\courses\javascript-text.json"
        FileClose $2
        IfErrors failed
        System::Call 'kernel32::MoveFileExW(w "$INSTDIR\course-source.new", w "$INSTDIR\course-source.txt", i 9)i.r3'
        StrCmp $3 0 failed
    ${EndIf}
    CreateShortcut "$DESKTOP\枝火.lnk" "$INSTDIR\ZhiHuoStart.exe" "" "$INSTDIR\ZhiHuo.exe" 0 SW_SHOWNORMAL "" "枝火 · 前端工坊"
    CreateShortcut "$SMPROGRAMS\枝火.lnk" "$INSTDIR\ZhiHuoStart.exe" "" "$INSTDIR\ZhiHuo.exe" 0 SW_SHOWNORMAL "" "枝火 · 前端工坊"
    WriteRegStr HKCU "${REGKEY}" "DisplayName" "枝火 · 前端工坊"
    WriteRegStr HKCU "${REGKEY}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${REGKEY}" "DisplayIcon" "$INSTDIR\ZhiHuo.exe"
    WriteRegStr HKCU "${REGKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${REGKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegDWORD HKCU "${REGKEY}" "NoModify" 1
    WriteRegDWORD HKCU "${REGKEY}" "NoRepair" 1
    StrCpy $1 "程序已更新，但桌面入口或卸载信息未能写入。请重新运行安装以修复入口。"
    IfErrors failed
    SetErrorLevel 0
    Goto done
failed:
    MessageBox MB_OK|MB_ICONEXCLAMATION "$1" /SD IDOK
    Abort "$1"
done:
SectionEnd

Section "Uninstall"
    SetShellVarContext current
    SetRegView 64
    ClearErrors
    Delete "$INSTDIR\ZhiHuo.exe"
    IfErrors 0 +3
        MessageBox MB_OK|MB_ICONINFORMATION "请关闭枝火窗口后再卸载。" /SD IDOK
        Abort
    Delete "$DESKTOP\枝火.lnk"
    Delete "$SMPROGRAMS\枝火.lnk"
    Delete "$INSTDIR\Uninstall.exe"
    Delete "$INSTDIR\ZhiHuoStart.exe"
    Delete "$INSTDIR\ZhiHuo.previous"
    Delete "$INSTDIR\failed-update.txt"
    Delete "$INSTDIR\manual-updates.flag"
    Delete "$INSTDIR\course-source.txt"
    Delete "$INSTDIR\course-source.new"
    DeleteRegKey HKCU "${REGKEY}"
    RMDir "$INSTDIR"
SectionEnd
