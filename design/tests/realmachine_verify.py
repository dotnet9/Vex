"""真机验证 v2：TOPMOST 点击 + PrintWindow 截图。"""
import sys, time, ctypes
import ctypes.wintypes as wt
from realmachine import capture_directory, find_vex, foreground, print_shot, click, key

u = ctypes.windll.user32
out = capture_directory()

wins = find_vex(); hwnd, title = wins[0]
print('title:', title)
SWP = 0x0001 | 0x0040  
u.SetWindowPos(hwnd, -1, 0, 0, 0, 0, SWP)  
time.sleep(0.4)

rr = wt.RECT()
u.GetWindowRect(hwnd, ctypes.byref(rr))
print('rect:', rr.left, rr.top, rr.right, rr.bottom)

print_shot(out + r'\21-initial.png', hwnd)
click(rr.left + 580, rr.top + 220)
print('clicked')
time.sleep(0.5)
print_shot(out + r'\22-after-click.png', hwnd)

key(0x0D)  
time.sleep(0.6)
print_shot(out + r'\23-after-enter.png', hwnd)

key(0x41, 3)  
time.sleep(0.5)
print_shot(out + r'\24-after-type.png', hwnd)
u.SetWindowPos(hwnd, -2, 0, 0, 0, 0, SWP)  
print('done')
