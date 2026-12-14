"""Audit or update the single local workshop. A clean build also tests a fresh installation."""
import argparse
import json
from one_app import sync, status, install, deliver, DesktopSetupIncomplete

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    mode=parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--sync','--release',dest='sync',action='store_true')
    mode.add_argument('--clean-build',action='store_true',help='Compile the launcher and app from scratch, then publish to the fixed path')
    mode.add_argument('--install',action='store_true',help='Complete the per-user install including a verified desktop shortcut')
    mode.add_argument('--status',action='store_true')
    args=parser.parse_args()
    try:
        if args.status:result=status()
        elif args.install:result=install()
        elif args.clean_build:result=sync(clean=True)
        else:result=deliver()
    except DesktopSetupIncomplete as exc:
        state=status()
        print(json.dumps(state,ensure_ascii=False,indent=2))
        parser.exit(3,"桌面安装尚未完成，已有程序和学习记录已保留。"+str(exc)+"\n")
    print(json.dumps(result,ensure_ascii=False,indent=2))

if __name__=='__main__':main()
