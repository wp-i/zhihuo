"""Build a local, device-specific signed desktop update. Only public material is shipped."""
import ctypes as c
from ctypes import wintypes as wt
from pathlib import Path
import hashlib
import os
import tempfile
from cryptography.hazmat.primitives import serialization,hashes
from cryptography.hazmat.primitives.asymmetric import rsa,padding

DOMAIN=b'ZhiHuo.windows.x64.workshop.v1\x00'
KEY=Path(__file__).resolve().parents[2]/'zhihuo-local-publisher'/'signer.dpapi'
class Blob(c.Structure):
    _fields_=[('size',wt.DWORD),('data',c.POINTER(c.c_ubyte))]

def protect(data,decode=False):
    arr=(c.c_ubyte*len(data)).from_buffer_copy(data)
    src=Blob(len(data),arr)
    dst=Blob()
    dll=c.WinDLL('crypt32',use_last_error=True)
    method=dll.CryptUnprotectData if decode else dll.CryptProtectData
    method.argtypes=[c.POINTER(Blob),c.c_void_p,c.c_void_p,c.c_void_p,c.c_void_p,wt.DWORD,c.POINTER(Blob)]
    method.restype=wt.BOOL
    if not method(c.byref(src),None,None,None,None,1,c.byref(dst)):
        raise c.WinError(c.get_last_error())
    try:
        return c.string_at(dst.data,dst.size)
    finally:
        free=c.windll.kernel32.LocalFree
        free.argtypes=[c.c_void_p]
        free.restype=c.c_void_p
        free(dst.data)

def signer(create=False):
    if create and not KEY.exists():
        key=rsa.generate_private_key(public_exponent=65537,key_size=3072)
        blob=protect(key.private_bytes(serialization.Encoding.DER,serialization.PrivateFormat.PKCS8,serialization.NoEncryption()))
        KEY.parent.mkdir(exist_ok=True)
        with KEY.open('xb') as stream:
            stream.write(blob)
    key=serialization.load_der_private_key(protect(KEY.read_bytes(),True),password=None)
    if key.key_size!=3072 or key.public_key().public_numbers().e!=65537:
        raise ValueError('Unexpected local signing key')
    return key

def public(key):
    return key.public_key().public_numbers().n.to_bytes(384,'big')

def encode(data,key):
    if not (4096<=len(data)<=32*1024*1024):
        raise ValueError('Unexpected application size')
    digest=DOMAIN+hashlib.sha256(data).digest()
    signature=key.sign(digest,padding.PKCS1v15(),hashes.SHA256())
    key.public_key().verify(signature,digest,padding.PKCS1v15(),hashes.SHA256())
    return signature+data

def atomic(path,data):
    with tempfile.NamedTemporaryFile(dir=path.parent,delete=False,suffix='.tmp') as f:
        stage=Path(f.name)
        f.write(data)
    try:
        if stage.read_bytes()!=data: raise OSError('Staging check failed')
        os.replace(stage,path)
    finally:
        stage.unlink(missing_ok=True)

def publish(folder,content,key):
    identity=folder/'ZhiHuo.publisher'
    if identity.exists() and identity.read_bytes()!=public(key):
        raise ValueError('Publisher differs from the original channel. Reinstall interactively to change the publisher.')
    data=encode(content,key)
    atomic(identity,public(key))
    atomic(folder/'ZhiHuo.zhup',data)
