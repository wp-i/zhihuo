"""Compile the WPF verifier shared by portable and installed UI checks."""
import subprocess

from release_common import FX, ROOT


def compile_verifier(directory):
    verifier = directory / "Verify.exe"
    references = ("WindowsBase.dll", "PresentationCore.dll", "PresentationFramework.dll", "UIAutomationTypes.dll")
    subprocess.run([
        FX / "csc.exe", "/nologo", "/target:exe", "/platform:x64", "/codepage:65001",
        "/out:" + str(verifier), "/r:System.dll", "/r:System.Core.dll", "/r:System.Xaml.dll",
        *("/r:" + str(FX / "WPF" / name) for name in references),
        "/r:" + str(ROOT / "vendor/ICSharpCode.AvalonEdit.dll"),
        *sorted((ROOT / "tests").glob("*.cs")),
    ], check=True)
    return verifier
