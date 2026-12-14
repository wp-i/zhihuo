"""Test the handoff between automatic sync and the native desktop installer."""
import json
from pathlib import Path
import subprocess
import tempfile
from unittest.mock import patch
import one_app as app

def check():
    with tempfile.TemporaryDirectory(dir=app.BASE/'work',prefix='verify-delivery-') as tmp:
        root=Path(tmp)
        desktop=root/'Desktop'
        desktop.mkdir()
        shortcut=desktop/'枝火.lnk'
        receipt=root/'desktop-installed.txt'
        assert app.directory_add_error(desktop)==0 and not list(desktop.iterdir())
        assert app.directory_add_error(root/'missing') in (2,3)
        def status(state,err=0):
            initial={'entry':str(app.HOME/app.ENTRY),'sha256':'build','hostSha256':'host',
                     'profileDirectory':'old-profile','desktopPath':str(shortcut),
                     'desktopState':state,'desktopVerified':state=='linked','desktopWriteError':err}
            initial['desktopSetup']=app.desktop_completion(initial,root)
            return initial
        denied=status('missing',5)
        pending=status('missing')
        ok=status('linked')
        bad=status('conflict')
        assert denied['desktopSetup']=='needs-write-access' and pending['desktopSetup']=='pending'
        reply={'desktopState':'linked','desktopPath':str(shortcut),'binary':str(app.HOME/app.ENTRY)}
        native=subprocess.CompletedProcess([],0,json.dumps(reply).encode('utf8'))
        def fail(state):
            with patch.object(app,'sync',return_value=state):
                try:app.deliver()
                except app.DesktopSetupIncomplete:return
                raise AssertionError('Accepted incomplete desktop setup')
        with patch.object(app.subprocess,'run',return_value=native) as invoke:
            fail(denied)
            fail(bad)
            invoke.assert_not_called()
            with patch.object(app,'status',return_value=ok),patch.object(app,'sync',side_effect=[pending,ok]):
                assert app.deliver()['desktopVerified']
                assert app.deliver()['desktopVerified']
                assert invoke.call_count==1 and invoke.call_args[0][0]==[app.HOME/app.ENTRY,'--install']
            with patch.object(app,'status',return_value=pending):
                fail(pending)
                assert invoke.call_count==2
            receipt.write_text(str(shortcut)+'\n',encoding='utf8')
            removed=status('missing')
            assert removed['desktopSetup']=='removed-after-install'
            with patch.object(app,'sync',return_value=removed),patch.object(app,'status',return_value=ok):
                assert app.deliver()==removed and invoke.call_count==2
                assert app.install()['desktopVerified'] and invoke.call_count==3
        assert not list(desktop.iterdir())
    print('PASS diagnostic, denied access, resumed install, verification, repeat sync, deletion and explicit repair')

if __name__=='__main__':check()
