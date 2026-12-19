#!/system/bin/sh
SKIPUNZIP=0

ui_print "****************************************"
ui_print "  菠萝Y700批量卸载 (KernelSU WebUI 模块)"
ui_print "  作者: 菠萝味的鱼Z | 版本: v1.0.1"
ui_print "****************************************"
ui_print "- 安装后在 KernelSU 管理器点击本模块【打开】即可批量卸载软件"

set_perm_recursive "$MODPATH" 0 0 0755 0644
set_perm_recursive "$MODPATH/webroot" 0 0 0755 0644
