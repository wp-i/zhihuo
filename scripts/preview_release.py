"""Compatibility alias for the retired preview command."""
import sys
from sync_local import main
if __name__=='__main__':
    if len(sys.argv)==1:sys.argv.append('--sync')
    main()
