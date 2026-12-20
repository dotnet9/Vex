"""步骤2：点击编辑区空白 → 截图（看光标）→ 敲回车 → 截图（看拆块）。"""
import os
import ctypes
import ctypes.wintypes as wt
import time
from realmachine import find_vex, foreground, print_shot as shot, click, key, capture_directory

wins = find_vex()
hwnd, title = wins[0]
foreground(hwnd)
r = wt.RECT()
ctypes.windll.user32.GetWindowRect(hwnd, ctypes.byref(r))

x = r.left + 580
y = r.top + 200
click(x, y)
print('clicked', x, y)
shot(os.path.join(capture_directory(), '02-after-click.png'), hwnd)
print('saved 02-after-click')
key(0x0D)  
print('pressed Enter')
time.sleep(0.5)
shot(os.path.join(capture_directory(), '03-after-enter.png'), hwnd)
print('saved 03-after-enter')
