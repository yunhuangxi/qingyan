#define UNICODE
#define _UNICODE
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <shlobj.h>
#include <sddl.h>
#include <dbt.h>
#include <winevt.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Data.Json.h>
#include <string>
#include <vector>
#include <set>
#include <map>
#include <algorithm>
#include <memory>
#include <cwctype>
using namespace winrt::Windows::Data::Json;
using namespace std;
using S=std::wstring;
static S home,app,sid;
static HWND mainWindow;
static HANDLE quitEvent,instance,logMutex;
static HICON normalIcon,alarmIcon;
static HWINEVENTHOOK hook;
static NOTIFYICONDATAW icon{};
static UINT restarted;
static bool alarm=false;
static bool localUpdates=true,confirmExit=true,daily=true,usb=false,clean=false,quiet=true,monitor=true,pop=true,observe=true,aiOn=true;
static int idleMinutes=8,every=1;
static map<S,ULONGLONG> recent;
static set<HWND> windows;
static vector<S> pending;
static HANDLE worker=nullptr;
struct Rule{S path,cls,title;bool allow;};
static vector<Rule> rules;
static bool rulesValid=true;
static S profileScope;
S lower(S s){if(s.size())CharLowerBuffW(&s[0],(DWORD)s.size());return s;}
bool has(const S& text,initializer_list<const wchar_t*> parts){for(auto s:parts)if(text.find(s)!=S::npos)return true;return false;}
ULONGLONG ticks(FILETIME t){return ((ULONGLONG)t.dwHighDateTime<<32)+t.dwLowDateTime;}
ULONGLONG now(){FILETIME ft;GetSystemTimeAsFileTime(&ft);return ticks(ft);}
ULONGLONG stamp(const S& name){WIN32_FILE_ATTRIBUTE_DATA d{};return GetFileAttributesExW((home+name).c_str(),GetFileExInfoStandard,&d)?ticks(d.ftLastWriteTime):0;}
S readText(const S& n){
 HANDLE f=CreateFileW((home+n).c_str(),GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,nullptr,OPEN_EXISTING,0,nullptr);if(f==INVALID_HANDLE_VALUE)return L"";
 DWORD size=GetFileSize(f,nullptr);if(size>4*1024*1024||!size){CloseHandle(f);return L"";}string raw(size,' ');DWORD nread=0;
 BOOL ok=ReadFile(f,raw.data(),size,&nread,nullptr);CloseHandle(f);if(!ok)return L"";
 S s(nread,L' ');int nchar=MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,raw.data(),nread,s.data(),nread);s.resize(nchar);
 if(!s.empty()&&s[0]==0xfeff)s.erase(0,1);return s;}
void load(){
 static ULONGLONG so=0,sr=0;auto a=stamp(L"settings.json"),b=stamp(L"rules.json");
 try{if(!a&&so)throw 1;
 if(a&&a!=so){auto o=JsonObject::Parse(readText(L"settings.json"));
 if(!o.Size())throw 1;
 for(auto k:{L"Idle",L"Interval",L"Days",L"MB",L"AIEvery",L"AIAge"}){
 if(o.HasKey(k)&&(o.GetNamedValue(k).ValueType()!=JsonValueType::Number||o.GetNamedNumber(k)<1))throw 1;}
 for(auto k:{L"AIClock",L"AIAnchor",L"Exclusions",L"AIFolders",L"Theme"})
 if(o.HasKey(k)&&o.GetNamedValue(k).ValueType()!=JsonValueType::String)throw 1;
 for(auto k:{L"UseClam",L"JointDefender",L"ConfirmExit",L"UpdateBeforeScan",L"AIEnabled",L"Daily",L"Usb",L"Monitor",L"AutoClean",L"Quiet",L"Pop",L"Observe"})
 if(o.HasKey(k)&&o.GetNamedValue(k).ValueType()!=JsonValueType::Boolean)throw 1;
 localUpdates=o.GetNamedBoolean(L"UpdateBeforeScan",true);
 confirmExit=o.GetNamedBoolean(L"ConfirmExit",true);
 aiOn=o.GetNamedBoolean(L"AIEnabled",true);daily=o.GetNamedBoolean(L"Daily",true);usb=o.GetNamedBoolean(L"Usb",false);monitor=o.GetNamedBoolean(L"Monitor",true);
 clean=o.GetNamedBoolean(L"AutoClean",false);quiet=o.GetNamedBoolean(L"Quiet",true);
 pop=o.GetNamedBoolean(L"Pop",true);observe=o.GetNamedBoolean(L"Observe",true);idleMinutes=(int)o.GetNamedNumber(L"Idle",8);every=(int)o.GetNamedNumber(L"Interval",1);
 idleMinutes=clamp(idleMinutes,1,360);every=clamp(every,1,365);so=a;}}
 catch(...){so=~0ULL;localUpdates=clean=usb=pop=aiOn=observe=daily=monitor=false;}
 if(b!=sr||!rulesValid){rules.clear();rulesValid=!b;if(b)try{
 auto xs=JsonArray::Parse(readText(L"rules.json"));vector<Rule> next;
 for(auto const& x:xs){auto o=x.GetObject();S act(o.GetNamedString(L"Action"));if(act!=L"放行"&&act!=L"拦截")throw 1;
 S target(o.GetNamedString(L"File"));
 if(target.size()<3||target[1]!=L':'||target[2]!=L'\\'||o.GetNamedString(L"Class").empty()||o.GetNamedString(L"Title").empty())throw 1;
 next.push_back({lower(target),S(o.GetNamedString(L"Class")),S(o.GetNamedString(L"Title")),act==L"放行"});}
 rules.swap(next);sr=b;rulesValid=true;
 }catch(...){rulesValid=false;}else sr=0;}}
void appendUTF(const S& name,S text,DWORD mode){
 HANDLE f=CreateFileW((home+name).c_str(),FILE_APPEND_DATA,FILE_SHARE_READ,nullptr,mode,FILE_ATTRIBUTE_NORMAL,nullptr);
 if(f==INVALID_HANDLE_VALUE)return;
 int len=WideCharToMultiByte(CP_UTF8,0,text.c_str(),(int)text.size(),nullptr,0,nullptr,nullptr);
 string data(len,' ');WideCharToMultiByte(CP_UTF8,0,text.c_str(),(int)text.size(),data.data(),len,nullptr,nullptr);
 DWORD n;WriteFile(f,data.data(),len,&n,nullptr);CloseHandle(f);}
void logRow(const S& kind,const S& title,const S& msg){
 DWORD acquired=WaitForSingleObject(logMutex,300);if(acquired!=WAIT_OBJECT_0&&acquired!=WAIT_ABANDONED)return;
 try{SYSTEMTIME st;GetLocalTime(&st);wchar_t time[80];
 swprintf_s(time,L"%04u-%02u-%02u %02u:%02u:%02u",st.wYear,st.wMonth,st.wDay,st.wHour,st.wMinute,st.wSecond);
 JsonObject j;auto str=[&](const wchar_t* key,const S& value){j.SetNamedValue(key,JsonValue::CreateStringValue(value));};
 str(L"Name",title);str(L"Kind",kind);str(L"Value",time);str(L"When",time);str(L"Note",msg);j.SetNamedValue(L"Warn",JsonValue::CreateBooleanValue(true));
 WIN32_FILE_ATTRIBUTE_DATA info{};if(!GetFileAttributesExW((home+L"activity.jsonl").c_str(),GetFileExInfoStandard,&info)||info.nFileSizeLow<4194304)
 appendUTF(L"activity.jsonl",S(j.Stringify())+L"\n",OPEN_ALWAYS);
 appendUTF(L"attention",time,CREATE_ALWAYS);
 }catch(...){}
 ReleaseMutex(logMutex);}
void inspect(HWND h){
 if(!IsWindowVisible(h)||GetAncestor(h,GA_ROOT)!=h)return;
 wchar_t caption[501]{},cls[256]{};int len=GetWindowTextW(h,caption,501);if(len<2||len>=499||!GetClassNameW(h,cls,256)||wcscmp(cls,L"#32770")==0)return;
 S title(caption),t=lower(title);
 if(has(t,{L"保存",L"登录",L"登入",L"密码",L"验证",L"确认",L"文件",L"安全",L"更新系统",L"付款",L"身份",L"权限",L"授权",L"save",L"sign in",L"password",L"security",L"login",L"confirm",L"支付",L"卸载",L"安装程序"}))return;
 bool ad=has(t,{L"热点资讯",L"今日热点",L"精选推荐",L"精彩推荐",L"每日推荐",L"推广广告",L"广告推广",L"今日推荐",L"限时特惠",L"热门资讯",L"每日资讯",L"热门推荐",L"产品推荐",L"广告弹窗",L"开屏广告",L"会员特惠"});
 if(!ad&&rules.empty())return;
 DWORD id=0;GetWindowThreadProcessId(h,&id);if(id<=4||id==GetCurrentProcessId())return;
 HANDLE pr=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,id);if(!pr)return;
 wchar_t file[4096]{};DWORD chars=4096;BOOL ok=QueryFullProcessImageNameW(pr,0,file,&chars);CloseHandle(pr);if(!ok)return;
 S path(file),p=lower(path),name=p.substr(p.rfind(L'\\')+1);
 if(!profileScope.empty()&&p.rfind(profileScope,0)!=0)return;
 wchar_t winDir[MAX_PATH];GetWindowsDirectoryW(winDir,MAX_PATH);
 if(p.rfind(lower(S(winDir)+L"\\"),0)==0||p==lower(app)||has(name,{L"defend",L"security",L"huorong",L"hips",L"kaspersky",L"avp.exe",L"antivirus",L"msmpeng",L"360safe",L"360tray",L"360sd",L"smartscreen",L"credential",L"windowssecurity",L"msiexec",L"consent",L"systemsettings",L"winlogon"}))return;
 bool close=ad&&has(name,{L"adpopup",L"notifylauncher",L"popnews",L"advertpopup",L"mininews",L"news_popup",L"popad",L"sogoumininews"});
 for(auto& r:rules)if(r.path==p&&r.cls==cls&&(r.title==title||(r.allow&&r.title==L"*"))){if(r.allow)return;close=true;}
 close=pop&&rulesValid&&close;
 if(!close&&(!observe||!ad))return;
 DWORD check=0;GetWindowThreadProcessId(h,&check);wchar_t text[501]{};GetWindowTextW(h,text,501);if(id!=check||title!=text)return;
 bool posted=close&&PostMessageW(h,WM_CLOSE,0,0);S key=p+cls+(posted?L"1":L"0");
 if(recent.size()>256)recent.clear();auto n=GetTickCount64();auto it=recent.find(key);if(it!=recent.end()&&n-it->second<12000)return;recent[key]=n;
 logRow(L"窗口守护",posted?L"已请求关闭推广窗口":L"待复核的推广窗口",path+L"  ·  "+cls);}
void CALLBACK seen(HWINEVENTHOOK,DWORD,HWND h,LONG obj,LONG child,DWORD,DWORD){
 if((pop||observe)&&obj==OBJID_WINDOW&&!child&&h&&windows.size()<150){windows.insert(h);if(windows.size()==1)SetTimer(mainWindow,3,160,nullptr);}}
bool fullscreen(){HWND h=GetForegroundWindow();MONITORINFO m{};m.cbSize=sizeof(m);RECT r{};
 if(!GetMonitorInfoW(MonitorFromWindow(h,MONITOR_DEFAULTTONEAREST),&m)||!GetWindowRect(h,&r))return false;
 return r.left<=m.rcMonitor.left&&r.right>=m.rcMonitor.right&&r.top<=m.rcMonitor.top&&r.bottom>=m.rcMonitor.bottom&&!(GetWindowLongW(h,GWL_STYLE)&WS_CAPTION);}
void startWorker(){if(worker||pending.empty()||(quiet&&fullscreen()))return;
 S arg=pending.front();pending.erase(pending.begin());S cmd=L"\""+app+L"\" --maintenance "+arg;
 STARTUPINFOW si{};si.cb=sizeof(si);si.dwFlags=STARTF_USESHOWWINDOW;si.wShowWindow=SW_HIDE;PROCESS_INFORMATION pi{};
 if(CreateProcessW(app.c_str(),cmd.data(),nullptr,nullptr,FALSE,CREATE_NO_WINDOW,nullptr,nullptr,&si,&pi)){CloseHandle(pi.hThread);worker=pi.hProcess;}
 else logRow(L"后台",L"无法启动维护进程",L"请保持运行包中的文件在同一目录");}
void queue(const S& task){if(find(pending.begin(),pending.end(),task)==pending.end())pending.push_back(task);startWorker();}
void check(){
 if(quiet&&fullscreen()||worker)return;
 if(aiOn){auto raw=readText(L"ai-due");auto due=_wcstoui64(raw.c_str(),nullptr,10);if(!due||due>2650467743999999999ULL||raw.find_first_not_of(L"0123456789")!=S::npos||due<=now()){queue(L"ai");return;}}
 LASTINPUTINFO li{sizeof(li),0};bool idle=GetLastInputInfo(&li)&&(GetTickCount()-li.dwTime)/60000>=(DWORD)idleMinutes;
 auto due=[](S name,ULONGLONG sec){auto old=stamp(name);return now()>old+sec*10000000ULL;};
 if(idle&&(daily&&due(L"quick.ok",86400ULL*every)||clean&&due(L"clean.ok",86400))&&due(L"attempt",10800))queue(L"idle");
 else if(localUpdates&&due(L"local-db.ok",86400)&&due(L"local-db.try",3600))queue(L"definitions");
 else if(monitor&&due(L"watch",900))queue(L"watch");}
void tray(DWORD what){
 icon.cbSize=sizeof(icon);icon.hWnd=mainWindow;icon.uID=8;icon.uFlags=NIF_ICON|NIF_TIP|NIF_MESSAGE;icon.uCallbackMessage=WM_APP+1;icon.hIcon=alarm?alarmIcon:normalIcon;
 wcscpy_s(icon.szTip,alarm?L"清晏 · 有待查看的记录":L"清晏 · 后台守护");
 Shell_NotifyIconW(what,&icon);}
void openMain(){
 HWND prev=FindWindowW(nullptr,L"清晏");if(prev){ShowWindow(prev,SW_RESTORE);SetForegroundWindow(prev);return;}
 ShellExecuteW(nullptr,L"open",app.c_str(),nullptr,nullptr,SW_SHOWNORMAL);}
LRESULT CALLBACK handle(HWND h,UINT msg,WPARAM w,LPARAM l){
 if(restarted&&msg==restarted){tray(NIM_ADD);return 0;}
 switch(msg){
 case WM_APP+1:if(l==WM_LBUTTONDBLCLK)openMain();else if(l==WM_RBUTTONUP){
 HMENU m=CreatePopupMenu();AppendMenuW(m,MF_STRING,1,L"打开清晏");AppendMenuW(m,MF_STRING,2,L"退出后台守护");
 POINT p;GetCursorPos(&p);SetForegroundWindow(h);int id=TrackPopupMenu(m,TPM_RETURNCMD|TPM_RIGHTBUTTON,p.x,p.y,0,h,nullptr);DestroyMenu(m);if(id==1)openMain();if(id==2){load();
 if(!confirmExit||MessageBoxW(h,L"退出后，清晏的计划任务和弹窗监测会暂停。确定退出后台守护？",L"清晏",MB_YESNO|MB_DEFBUTTON2|MB_ICONQUESTION)==IDYES)DestroyWindow(h);}}return 0;
 case WM_DEVICECHANGE:if(w==DBT_DEVICEARRIVAL&&usb&&l&&((DEV_BROADCAST_HDR*)l)->dbch_devicetype==DBT_DEVTYP_VOLUME){
 DWORD mask=((DEV_BROADCAST_VOLUME*)l)->dbcv_unitmask;
 for(int i=0;i<26;i++)if(mask&(1<<i)){S root=S(1,(wchar_t)(L'A'+i))+L":\\";if(GetDriveTypeW(root.c_str())==DRIVE_REMOVABLE)queue(root);}}break;
 case WM_TIMER:if(w==1){if(WaitForSingleObject(quitEvent,0)==WAIT_OBJECT_0){DestroyWindow(h);return 0;}
 if(worker&&WaitForSingleObject(worker,0)==WAIT_OBJECT_0){CloseHandle(worker);worker=nullptr;}startWorker();
 static int ticks=0;if(++ticks%4==0){load();bool next=stamp(L"attention")>stamp(L"read");if(alarm!=next){alarm=next;tray(NIM_MODIFY);}}}
 if(w==2){load();check();}if(w==3){KillTimer(h,3);set<HWND> copy;copy.swap(windows);load();if(pop||observe)for(auto wnd:copy)inspect(wnd);}return 0;
 case WM_APP+2:logRow(L"系统防护",L"Defender 有新的安全事件",L"请在病毒查杀或 Windows 安全中心查看");return 0;
 case WM_DESTROY:tray(NIM_DELETE);PostQuitMessage(0);return 0;}
 return DefWindowProcW(h,msg,w,l);}
DWORD WINAPI notice(EVT_SUBSCRIBE_NOTIFY_ACTION action,PVOID,EVT_HANDLE){if(action==EvtSubscribeActionDeliver)PostMessageW(mainWindow,WM_APP+2,0,0);return 0;}
int WINAPI wWinMain(HINSTANCE hi,HINSTANCE,PWSTR,int){
 winrt::init_apartment(winrt::apartment_type::single_threaded);
 HANDLE tok=nullptr;if(!OpenProcessToken(GetCurrentProcess(),TOKEN_QUERY,&tok))return 1;
 BYTE buf[512]{};DWORD needed;TOKEN_ELEVATION elevation{};
 if(GetTokenInformation(tok,TokenElevation,&elevation,sizeof(elevation),&needed)&&elevation.TokenIsElevated)return 3;
 if(!GetTokenInformation(tok,TokenUser,buf,sizeof(buf),&needed))return 1;LPWSTR us=nullptr;ConvertSidToStringSidW(((TOKEN_USER*)buf)->User.Sid,&us);sid=us;LocalFree(us);CloseHandle(tok);
 S id=L"Local\\Qingyan.Tray."+sid;
 wchar_t actual[MAX_PATH]{},profile[4096]{};if(SUCCEEDED(SHGetFolderPathW(nullptr,CSIDL_LOCAL_APPDATA,nullptr,0,actual))&&GetEnvironmentVariableW(L"LOCALAPPDATA",profile,4096)&&_wcsicmp(profile,actual)){id+=L".Profile";profileScope=lower(S(profile)+L"\\");}
 instance=CreateMutexW(nullptr,TRUE,id.c_str());if(!instance||GetLastError()==ERROR_ALREADY_EXISTS)return 0;
 quitEvent=CreateEventW(nullptr,FALSE,FALSE,(id+L".Stop").c_str());
 logMutex=CreateMutexW(nullptr,FALSE,(L"Local\\QingYan.Log."+sid).c_str());
 wchar_t path[4096];auto n=GetEnvironmentVariableW(L"LOCALAPPDATA",path,4096);if(!n||n>=4096)return 2;home=S(path)+L"\\Qingyan\\";CreateDirectoryW(home.c_str(),nullptr);
 GetModuleFileNameW(nullptr,path,4096);app=S(path);app=app.substr(0,app.rfind(L'\\')+1)+L"清晏.exe";
 WNDCLASSW wc{};wc.hInstance=hi;wc.lpszClassName=L"Qingyan.Tray";wc.lpfnWndProc=handle;RegisterClassW(&wc);
 mainWindow=CreateWindowW(wc.lpszClassName,L"QingyanTray",WS_OVERLAPPED,0,0,0,0,nullptr,nullptr,hi,nullptr);
 if(!mainWindow)return 4;load();restarted=RegisterWindowMessageW(L"TaskbarCreated");
 normalIcon=(HICON)LoadImageW(hi,MAKEINTRESOURCEW(10),IMAGE_ICON,0,0,LR_DEFAULTSIZE);alarmIcon=(HICON)LoadImageW(hi,MAKEINTRESOURCEW(11),IMAGE_ICON,0,0,LR_DEFAULTSIZE);
 tray(NIM_ADD);
 hook=SetWinEventHook(EVENT_OBJECT_SHOW,EVENT_OBJECT_SHOW,nullptr,seen,0,0,WINEVENT_OUTOFCONTEXT|WINEVENT_SKIPOWNPROCESS);
 if(!hook)logRow(L"窗口守护",L"窗口监听不可用",L"请检查 Windows 权限");
 EVT_HANDLE ev=EvtSubscribe(nullptr,nullptr,L"Microsoft-Windows-Windows Defender/Operational",L"*[System[(EventID=1116 or EventID=1118 or EventID=1119 or EventID=5001)]]",nullptr,nullptr,notice,EvtSubscribeToFutureEvents);
 SetTimer(mainWindow,1,1000,nullptr);SetTimer(mainWindow,2,60000,nullptr);
 if(aiOn&&stamp(L"ai-due")&&_wcstoui64(readText(L"ai-due").c_str(),nullptr,10)>0)check();
 MSG m{};while(GetMessageW(&m,nullptr,0,0)>0){TranslateMessage(&m);DispatchMessageW(&m);}
 if(ev)EvtClose(ev);if(hook)UnhookWinEvent(hook);if(worker)CloseHandle(worker);CloseHandle(logMutex);CloseHandle(quitEvent);ReleaseMutex(instance);CloseHandle(instance);return 0;}
