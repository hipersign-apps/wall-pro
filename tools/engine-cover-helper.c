#include <windows.h>
#include <stdio.h>
#include <string.h>
static const char* act; static int n;
static BOOL CALLBACK e(HWND h, LPARAM p){ char c[64]; GetClassNameA(h,c,64); if(strcmp(c,"HipersignWallEngine")) return TRUE;
 RECT r; GetWindowRect(h,&r); int main = !(GetWindowLongA(h,GWL_EXSTYLE)&WS_EX_TOOLWINDOW);
 if(!strcmp(act,"list")) printf("%s %ld,%ld %ldx%ld%s%s\n",main?"main ":"extra",r.left,r.top,r.right-r.left,r.bottom-r.top,IsIconic(h)?" MINIMISED":"",IsWindowVisible(h)?"":" HIDDEN");
 else if(main&&!strcmp(act,"min")) ShowWindow(h,SW_MINIMIZE); else if(main&&!strcmp(act,"max")) ShowWindow(h,SW_MAXIMIZE);
 else if(main&&!strcmp(act,"move")) SetWindowPos(h,0,100,80,700,400,SWP_NOZORDER|SWP_NOACTIVATE); else if(!main&&!strcmp(act,"hideextra")) ShowWindow(h,SW_HIDE);
 return TRUE; }
int main(int c,char**v){ act=c>1?v[1]:"list"; EnumWindows(e,0); return 0; }
