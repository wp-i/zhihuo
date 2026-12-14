"""Windows version, locking and local shortcut inspection for the single installation."""
import contextlib
import ctypes as ct
import hashlib
import os
from pathlib import Path
import struct

ROOT=Path(__file__).resolve().parents[1]
def workspace():
    # This untracked setting binds a checkout to an existing application, even across drives.
    local=ROOT/'local-workspace.txt'
    if not local.exists():return ROOT
    if local.resolve()!=local or local.stat().st_size>65536:
        raise ValueError('Invalid local workspace reference')
    folder=Path(local.read_text('utf-8-sig').strip())
    if (not folder.is_absolute() or folder.drive.startswith(chr(92)*2) or not folder.is_dir()
        or folder.resolve()!=folder or folder.parent==folder):
        raise ValueError('Expected an existing local project directory')
    return folder

BASE=workspace()
FX=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'

def sha(b):
    return hashlib.sha256(b).hexdigest().upper()

def inspect_app(path):
    dll=ct.windll.version
    size=dll.GetFileVersionInfoSizeW(str(path),None)
    if not size:
        raise ValueError('Missing Windows file version')
    info=ct.create_string_buffer(size)
    if not dll.GetFileVersionInfoW(str(path),0,size,info):
        raise ValueError('Cannot read executable metadata')
    def get(item):
        ptr=ct.c_void_p()
        length=ct.c_uint()
        if not dll.VerQueryValueW(info,item,ct.byref(ptr),ct.byref(length)):
            raise ValueError("Bad Windows version resource: "+item)
        return ptr,length.value
    value,size=get('\\')
    if size<16:
        raise ValueError('Invalid file version')
    values=ct.cast(value,ct.POINTER(ct.c_uint32))
    if values[0]!=0xFEEF04BD:
        raise ValueError('Bad version header')
    ms,ls=values[2],values[3]
    loc,_=get(r'\VarFileInfo\Translation')
    words=ct.cast(loc,ct.POINTER(ct.c_uint16))
    prefix='\\StringFileInfo\\%04x%04x\\'%(words[0],words[1])
    for field,expected in [('ProductName','枝火'),('FileDescription','枝火 · 前端工坊')]:
        if ct.wstring_at(get(prefix+field)[0])!=expected:
            raise ValueError('Not the ZhiHuo workshop')
    return (ms>>16,ms&65535,ls>>16,ls&65535)

@contextlib.contextmanager
def lock():
    kernel=ct.WinDLL('kernel32',use_last_error=True)
    create=kernel.CreateMutexW
    create.argtypes=[ct.c_void_p,ct.c_int,ct.c_wchar_p]
    create.restype=ct.c_void_p
    ptr=ct.c_void_p(create(None,False,r'Local\ZhihuoWorkshopSetup'))
    if not ptr:raise ct.WinError(ct.get_last_error())
    try:
        if kernel.WaitForSingleObject(ptr,15000) not in (0,128):
            raise RuntimeError("Another ZhiHuo release is active")
        try:yield
        finally:kernel.ReleaseMutex(ptr)
    finally:kernel.CloseHandle(ptr)

def version_text(v):
    return '.'.join(str(n) for n in v[:3])

def link_target(path):
    # Only inspect the stored path. This never opens a shortcut or resolves it over a network.
    try:
        data=path.read_bytes()
        if data[:4]!=b'L\x00\x00\x00':return None
        word=lambda start:struct.unpack_from('<H',data,start)[0]
        number=lambda start:struct.unpack_from('<I',data,start)[0]
        flags=number(20)
        pos=76
        if flags&1:pos+=2+word(pos)
        if flags&2:
            # When the .lnk is copied to the desktop, the original relative field
            # can be stale. Inspect the stored local LinkInfo without resolving UNC paths.
            size=number(pos)
            header=number(pos+4)
            if size<header or header<28 or pos+size>len(data):return None
            if number(pos+8)&1:
                def part(offset,wide):
                    if not offset:return ''
                    if not header<=offset<size:raise ValueError('Invalid link offset')
                    item=data[pos+offset:pos+size]
                    if wide:
                        return item[:len(item)//2*2].decode('utf-16-le','replace').split('\0',1)[0]
                    return item.split(b'\0',1)[0].decode('mbcs')
                unicode_path=header>=36 and number(pos+28)!=0
                absolute=part(number(pos+(28 if unicode_path else 16)),unicode_path)
                unicode_suffix=header>=36 and number(pos+32)!=0
                suffix=part(number(pos+(32 if unicode_suffix else 24)),unicode_suffix)
                if len(absolute)>=3 and absolute[0].isalpha() and absolute[1:3]==':\\':
                    if suffix and not absolute.lower().endswith(suffix.lower()):
                        absolute=os.path.join(absolute,suffix.lstrip('\\/'))
                    return os.path.normpath(absolute)
            pos+=size
        wide=bool(flags&128)
        for field in (4,8):
            if flags&field:
                length=word(pos)*(2 if wide else 1)
                pos+=2
                if pos+length>len(data):return None
                if field==8:
                    value=data[pos:pos+length].decode('utf-16-le' if wide else 'mbcs')
                    return os.path.normpath(os.path.join(path.parent,value))
                pos+=length
    except (OSError,ValueError,struct.error):return None
    return None


def directory_add_error(directory):
    """Ask Windows whether this process can add a file. Never touch directory contents."""
    from ctypes import wintypes as wt
    kernel=ct.WinDLL('kernel32',use_last_error=True)
    open_dir=kernel.CreateFileW
    open_dir.argtypes=[wt.LPCWSTR,wt.DWORD,wt.DWORD,wt.LPVOID,wt.DWORD,wt.DWORD,wt.HANDLE]
    open_dir.restype=wt.HANDLE
    close=kernel.CloseHandle
    close.argtypes=[wt.HANDLE]
    close.restype=wt.BOOL
    # FILE_ADD_FILE, share read/write/delete, OPEN_EXISTING, directory handle.
    handle=open_dir(str(directory),2,7,None,3,0x02000000,None)
    if handle==ct.c_void_p(-1).value:
        return ct.get_last_error() or -1
    close(handle)
    return 0
