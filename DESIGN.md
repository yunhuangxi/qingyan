---
version: alpha
name: 清晏 · 湖光
colors:
  primary: "#4DD9C4"
  on-primary: "#052B2A"
  background: "#0B1118"
  surface: "#121D29"
  line: "#253545"
  gold: "#DABB84"
  on-surface: "#EBF2F6"
  secondary: "#ABBDCC"
  amber: "#F2B461"
typography:
  headline-lg:
    fontFamily: Qingyan Serif
    fontSize: 27px
    fontWeight: 600
  body-md:
    fontFamily: Microsoft YaHei UI
    fontSize: 13px
  label-sm:
    fontFamily: JetBrains Mono
    fontSize: 12px
spacing:
  sm: 6px
  md: 12px
  lg: 24px
rounded:
  sm: 7px
  lg: 14px
components:
  activity-timestamp:
    textColor: "{colors.gold}"
  warning:
    textColor: "{colors.amber}"
  divider:
    backgroundColor: "{colors.line}"
  primary-action:
    backgroundColor: "{colors.primary}"
    textColor: "{colors.on-primary}"
---

## Overview

清晏是用来判断系统状态、审阅本地文件和处理任务的 Windows 工具。总览保留完整的青绿山水和金色月轮，工具页让出空间展示数据。主标识以相同的山、月与盾形构成，托盘沿用。

## Colors

墨蓝用于底层，青瓷色标明当前页面、焦点及主要操作。金色用于品牌，琥珀色提醒不可撤销的操作。浅色模式换为青白底、墨色字、深青交互色。用文字同步表达选中和风险。

## Typography

宋体仅用于品牌、页名与总览状态。控件和表格优先使用微软雅黑 UI，路径、时间与数值使用等宽字体。过长的行可悬停查看全文。

## Layout

左侧按防护、清理和系统分组，右侧从上到下为导航、任务、筛选、数据、所选操作和运行状态。内容靠左对齐，顶部留出拖动区。小窗优先保留数据行，宽窗口增加边距。总览从静态多卡片改为一张山水长卷、常用操作带和两栏真实数据。

## Components

结果表保留行虚拟化。选中由底色和左侧竖线指示，勾选框处理跨页范围。动作与视图切换分区。按钮、菜单和输入框保留键盘焦点，任务确认写明对象、数量和影响。
