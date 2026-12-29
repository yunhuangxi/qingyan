from fontTools.ttLib import TTFont
from fontTools import subset
from fontTools.varLib.instancer import instantiateVariableFont
from pathlib import Path
txt='清晏水镜明鉴涤尘安澜总览护航守望系统已开启监测防护运行正常待确认暂无检测结果发现威胁风险请关注安全中心病毒查杀磁盘清理空间分析启动项管理软件弹窗拦截进程网络体检恢复记录偏好设置轻简本地使用深度文件管家状态不可用检查中离线暂停实时快速扫描全局可选区域自定义异常引擎检索筛查健康设备流量进度待处理最近后台就绪静候授权随心随行新登录现在开始一键完成保持稳妥正常运转尚未启用病毒库更换完整性未知'
for p in Path('src').glob('*.cs'):txt+=''.join(c for c in p.read_text('utf-8') if '\u4e00'<=c<='\u9fff')
font=TTFont('resources/NotoSerifSC.ttf')
ss=subset.Subsetter()
ss.populate(text=txt)
ss.subset(font)
font=instantiateVariableFont(font,{'wght':600},inplace=True)
for rec in font['name'].names:
 if rec.nameID in [1,2,3,4,6,16,17,25]:
  rec.string=({1:'Qingyan Serif',2:'Regular',3:'QingyanSerif-SemiBold',4:'Qingyan Serif',6:'QingyanSerif-SemiBold',16:'Qingyan Serif',17:'Regular',25:'QingyanSerif'}[rec.nameID]).encode(rec.getEncoding())
font.save('resources/QingyanSerif.ttf')
print('Display font',len(set(txt)))
