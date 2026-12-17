Unicode true
RequestExecutionLevel user
ManifestDPIAware true
ManifestSupportedOS Win10
CRCCheck force
SetCompressor /SOLID lzma
AutoCloseWindow true
ShowInstDetails nevershow
ShowUninstDetails nevershow

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!include "nsDialogs.nsh"

Name "枝火 · 前端工坊"
Caption "枝火 ${VERSION} 安装程序"
OutFile "${DELIVERY}"
InstallDir "$LOCALAPPDATA\Programs\ZhiHuo"
BrandingText "枝火  ·  Windows x64"
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=2052 "ProductName" "枝火"
VIAddVersionKey /LANG=2052 "FileDescription" "枝火桌面安装程序"
VIAddVersionKey /LANG=2052 "FileVersion" "${VERSION}.0"
VIAddVersionKey /LANG=2052 "ProductVersion" "${VERSION}.0"
VIAddVersionKey /LANG=2052 "LegalCopyright" "© 2026 ZhiHuo contributors"

!define MUI_ICON "${WORKSHOP_ICON}"
!define MUI_UNICON "${WORKSHOP_ICON}"
Page custom ShowOptions ReadOptions
!insertmacro MUI_PAGE_INSTFILES
!define MUI_UNCONFIRMPAGE_TEXT_TOP "卸载当前账户的枝火和对应的快捷方式。学习进度、个人清单和草稿会保留，重新安装后可以继续使用。"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Var DesktopOption
Var OpenOption
Var DesktopChecked
Var OpenChecked

Function .onInit
    SetShellVarContext current
    SetRegView 64
    ; Fixed per-user path, including for silent installs.
    StrCpy $INSTDIR "$LOCALAPPDATA\Programs\ZhiHuo"
    SetErrorLevel 1
    ${IfNot} ${IsNativeAMD64}
    ${OrIfNot} ${AtLeastWin10}
        MessageBox MB_OK|MB_ICONEXCLAMATION "请在 Windows 10 或 Windows 11 的 x64 电脑上安装枝火。" /SD IDOK
        Abort
    ${EndIf}
    ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
    ${If} $0 < 528040
        MessageBox MB_OK|MB_ICONEXCLAMATION "枝火需要 .NET Framework 4.8 或更高版本。请先更新 Windows，再运行此安装包。无需安装开发工具。" /SD IDOK
        Abort
    ${EndIf}
    StrCpy $DesktopChecked 1
    StrCpy $OpenChecked 0
    ${If} ${FileExists} "$INSTDIR\ZhiHuo.exe"
    ${AndIfNot} ${FileExists} "$DESKTOP\枝火.lnk"
        StrCpy $DesktopChecked 0
    ${EndIf}
FunctionEnd

Function ShowOptions
    !insertmacro MUI_HEADER_TEXT "枝火 · 前端工坊   ${VERSION} 测试版" "此测试包未签名。只为当前账户安装，无需管理员权限。"
    nsDialogs::Create 1018
    Pop $0
    ${If} $0 == error
        Abort
    ${EndIf}
    ${NSD_CreateIcon} 0 4u 24u 24u ""
    Pop $0
    ${NSD_SetIconFromInstaller} $0 $1
    ${NSD_CreateLabel} 33u 4u 265u 14u "第一次写代码？用一行减法，让电车提前 5 秒出场。"
    Pop $0
    ${NSD_CreateLabel} 33u 20u 265u 14u "内置 12 个练习。无需账号和开发工具，可离线使用。"
    Pop $0
    ${NSD_CreateLabel} 0 44u 100% 13u "安装位置"
    Pop $0
    ${NSD_CreateLabel} 0 58u 100% 26u "$INSTDIR"
    Pop $0
    ${NSD_CreateLabel} 0 87u 100% 15u "从开始菜单打开枝火。更新时会保留练习进度和草稿。"
    Pop $0
    ${NSD_CreateCheckbox} 0 106u 100% 14u "在桌面创建快捷方式"
    Pop $DesktopOption
    ${NSD_SetState} $DesktopOption $DesktopChecked
    ${NSD_CreateCheckbox} 0 124u 100% 14u "安装完成后打开枝火"
    Pop $OpenOption
    ${NSD_Check} $OpenOption
    nsDialogs::Show
    ${NSD_FreeIcon} $1
FunctionEnd

Function ReadOptions
    ${NSD_GetState} $DesktopOption $DesktopChecked
    ${NSD_GetState} $OpenOption $OpenChecked
FunctionEnd

Function .onInstSuccess
    IfSilent done
    ${If} $OpenChecked == 1
        SetOutPath "$INSTDIR"
        Exec '"$INSTDIR\ZhiHuo.exe"'
        IfErrors 0 done
        MessageBox MB_OK|MB_ICONEXCLAMATION "已安装枝火。请从开始菜单打开，或检查程序文件是否可用。"
    ${EndIf}
done:
FunctionEnd

; The same checked helper owns installation and removal. It only accepts
; this user's canonical directory, never a path supplied via /D or _?=.
!macro Apply ACTION
    SetErrorLevel 1
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    ClearErrors
    File /oname=InstallFile.exe "${HELPER}"
    !if "${ACTION}" == "install"
        File /oname=ZhiHuo.exe "${WORKSHOP}"
        File /oname=LICENSE.txt "..\LICENSE"
        File /oname=THIRD-PARTY-NOTICES.txt "..\vendor\NOTICES.txt"
        WriteUninstaller "$PLUGINSDIR\Uninstall.exe"
    !endif
    StrCpy $1 "未能完成操作。请检查磁盘空间、文件权限和安装目录，再试一次。"
    IfErrors failed
retry:
    ClearErrors
    ExecWait '"$PLUGINSDIR\InstallFile.exe" ${ACTION} "$INSTDIR" "${SHA256}" "$DesktopChecked"' $0
    IfErrors failed
    ${If} $0 == 3
        MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "请先保存练习并关闭枝火，再点「重试」。" /SD IDCANCEL IDRETRY retry
        Abort "枝火仍在运行，操作已取消。"
    ${ElseIf} $0 == 4
        StrCpy $1 "这台电脑已经安装了更高版本的枝火。"
        Goto failed
    ${ElseIf} $0 == 5
        StrCpy $1 "另一个枝火安装窗口正在运行。请等待它结束。"
        Goto failed
    ${ElseIf} $0 == 2
        StrCpy $1 "程序没有通过完整性检查，请从 GitHub Releases 重新下载安装包。"
        Goto failed
    ${ElseIf} $0 == 6
        StrCpy $1 "安装位置或版本记录与当前安装包不符。请先检查「已安装的应用」中的枝火和 $INSTDIR，保留已有文件。"
        Goto failed
    ${ElseIf} $0 == 7
        MessageBox MB_OK|MB_ICONINFORMATION "枝火已安装。部分快捷方式同名或无法写入，原文件已保留。也可直接打开 $INSTDIR\ZhiHuo.exe。" /SD IDOK
    ${ElseIf} $0 != 0
        Goto failed
    ${EndIf}
    SetErrorLevel 0
    Goto done
failed:
    MessageBox MB_OK|MB_ICONEXCLAMATION "$1" /SD IDOK
    Abort "$1"
done:
!macroend

Section
    !insertmacro Apply "install"
SectionEnd

Section "Uninstall"
    SetShellVarContext current
    StrCpy $DesktopChecked 0
    !insertmacro Apply "remove"
SectionEnd
