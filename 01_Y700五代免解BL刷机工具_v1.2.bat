@echo off
setlocal enabledelayedexpansion
title Y700 五代免解BL 一键自动化刷机工具 v1.2
rem ============================================================
rem  Y700 五代（TB323FU）免解BL 一键自动化刷机工具   v1.2
rem  作者：闲鱼：菠萝味的鱼
rem  Copyright (C) 2026 菠萝味的鱼  All Rights Reserved
rem  本程序以 GBK 编码保存，请勿用编辑器另存为 UTF-8
rem ============================================================
set "PROG=Y700 五代 免解BL 一键自动化刷机工具"
set "VER=1.2"
set "AUTHOR=闲鱼：菠萝味的鱼"
set "SLOGAN=独家开发 · 最简单的一键自动化工具"
set "COPYRIGHT=Copyright (C) 2026 菠萝味的鱼  All Rights Reserved"
set "KIT=%~dp0"
set "KIT=%KIT:~0,-1%"
if defined Y700_KIT set "KIT=%Y700_KIT%"
set "RT=%KIT%\02_root_files"
set "ADB=%KIT%\04_tools\adb\adb.exe"

if not exist "%RT%\y7005ksu.img" goto :payload_missing
if not exist "%ADB%" goto :payload_missing
goto :menu

rem ============================================================
rem 主菜单
rem ============================================================
:menu
cls
call :banner
echo   [1] 检查机型            —— 第一次使用必做，防止刷错机
echo   [2] 第 1 步  刷 088 官方整包   （清空全部数据）
echo   [3] 第 2 步  刷 root           （init_boot + efisp，免黄字）
echo   [4] 第 3 步  验证结果
echo   [5] ★ 一键引导模式 ★    按 1→2→3 自动串联，只提示手工动作
echo   [6] 使用说明 / 救砖指引
echo   [0] 退出
echo.
echo  提示：不想一步步点就选 [5]，程序会带着你走完全流程。
echo.
set "SEL="
set /p "SEL=请输入序号 [0-6]："
if "!SEL!"=="1" goto :run_model
if "!SEL!"=="2" goto :run_flash
if "!SEL!"=="3" goto :run_root
if "!SEL!"=="4" goto :run_verify
if "!SEL!"=="5" goto :oneclick
if "!SEL!"=="6" goto :opt_help
if "!SEL!"=="0" goto :bye
goto :menu

:banner
echo  ================================================================
echo    %PROG%    v%VER%
echo    适配机型：联想拯救者 Y700 五代  TB323FU   (ZUXOS / Android 16)
echo    核心功能：不解锁 BL 线刷官方 088 + KernelSU root + 去掉开机黄字
echo  ----------------------------------------------------------------
echo    作者：%AUTHOR%        %SLOGAN%
echo    %COPYRIGHT%
echo    仅供个人学习研究使用；刷机有风险，后果自负。请勿倒卖或去除版权。
echo  ================================================================
exit /b 0

rem ============================================================
rem  菜单分发
rem ============================================================
:run_model
call :sub_model
goto :back_menu

:run_flash
call :sub_flash088
goto :back_menu

:run_root
call :sub_root
goto :back_menu

:run_verify
call :sub_verify
goto :back_menu

rem ============================================================
rem  一键引导模式
rem ============================================================
:oneclick
cls
call :banner
echo   ★ 一键引导模式 ★
echo  ----------------------------------------------------------------
echo   程序会按顺序带你走完：检查机型 → 刷 088 → 刷 root → 验证
echo   每一步之间只停下来提示你要做的设备动作，其余全自动。
echo.
set "DUMMY="
set /p "DUMMY=按回车开始第 1 项：检查机型 ..."
call :sub_model
if errorlevel 1 goto :back_menu
echo.
set "DUMMY="
set /p "DUMMY=机型通过。按回车进入第 2 项：刷 088 官方整包 ..."
call :sub_flash088
if errorlevel 1 goto :back_menu
echo.
echo  ================================================================
echo   接下来的手工步骤（必须由你完成）：
echo    1) 等平板自动重启，首次开机 1-3 分钟，出现初始设置页
echo       ※ 若停在 Recovery 提示 fs_mgr_mount_all：
echo          音量键选 Factory data reset → 电源键确认格式化后重启
echo       ※ 若进入普通 Recovery 菜单：选 Reboot system now
echo    2) 全程跳过：别连 WiFi、别登账号、别设密码
echo    3) 进桌面后确认：设置 - 关于平板 - 版本号 = 2.0.12.088
echo    4) 平板完全关机 → 按住【音量+】不松开 → 插 USB
echo    5) 等电脑设备管理器出现 9008(COMx)
echo  ================================================================
set "DUMMY="
set /p "DUMMY=做完上面 5 步后按回车，进入第 3 项：刷 root ..."
call :sub_root
if errorlevel 1 goto :back_menu
echo.
set "DUMMY="
set /p "DUMMY=刷 root 已完成。等平板开机（看底部无黄字）后按回车进入第 4 项：验证 ..."
call :sub_verify
echo.
echo  ================================================================
echo   一键引导流程结束。作者：%AUTHOR%
echo   如果帮到你，欢迎在闲鱼给个好评：菠萝味的鱼
echo  ================================================================
goto :back_menu

rem ============================================================
rem  子过程：机型检查
rem ============================================================
:sub_model
cls
call :banner
echo   [第 0 项] 机型检查
echo  ----------------------------------------------------------------
echo   操作：平板开机进系统，插 USB，开发者选项打开 USB 调试，
echo         平板弹窗点【允许】，然后按回车开始检查。
echo.
set "DUMMY="
set /p "DUMMY=按回车开始检查 ..."
echo.
if not exist "%ADB%" ( echo [错误] 找不到 adb："%ADB%" & exit /b 1 )
"%ADB%" start-server >nul 2>nul
echo [设备列表]
"%ADB%" devices
echo.
set /a DEV_OK=0
set /a DEV_UNAUTH=0
set /a DEV_OFF=0
for /f "skip=1 tokens=1,2" %%A in ('"%ADB%" devices 2^>nul') do (
  if /i "%%B"=="device" set /a DEV_OK+=1
  if /i "%%B"=="unauthorized" set /a DEV_UNAUTH+=1
  if /i "%%B"=="offline" set /a DEV_OFF+=1
)
if !DEV_OK! EQU 0 (
  if !DEV_UNAUTH! GTR 0 (
    echo [错误] 检测到未授权设备，请在平板弹窗上点击【允许 USB 调试】后重试。
    exit /b 1
  )
  if !DEV_OFF! GTR 0 (
    echo [错误] 检测到设备处于 offline 状态，请重新插拔数据线或重开 USB 调试后重试。
    exit /b 1
  )
  echo [错误] 未检测到 ADB 设备，请检查数据线连接与开发者选项中的 USB 调试开关。
  exit /b 1
)
if !DEV_OK! GTR 1 (
  echo [错误] 检测到多台 ADB 设备（!DEV_OK! 台），请断开其他手机/平板/模拟器后重试。
  exit /b 1
)
set "MODEL="
set "SYS="
set "BL="
set "SLOT="
for /f "tokens=*" %%M in ('"%ADB%" shell getprop ro.product.model 2^>nul') do set "MODEL=%%M"
for /f "tokens=*" %%V in ('"%ADB%" shell getprop ro.config.lgsi.fp.incremental 2^>nul') do set "SYS=%%V"
for /f "tokens=*" %%B in ('"%ADB%" shell getprop ro.boot.flash.locked 2^>nul') do set "BL=%%B"
for /f "tokens=*" %%S in ('"%ADB%" shell getprop ro.boot.slot_suffix 2^>nul') do set "SLOT=%%S"
echo [型号] !MODEL!
echo [系统] !SYS!
echo [BL锁] !BL!   （1 = 已锁，本工具不解锁 BL，属正常）
echo [槽位] !SLOT!   （仅 _a 槽可直接刷 root）
echo.
if /i "!SLOT!"=="_b" (
  echo  ----------------------------------------------------------------
  echo   [提示] 当前处于 B 槽（_b），必须先执行 [2] 刷 088 整包切回 A 槽，
  echo          不可跳过整包直接执行 [3] 刷 root，否则 root 不会生效！
  echo  ----------------------------------------------------------------
  echo.
)
if /i "!MODEL!"=="TB323FU" goto :sm_pass
echo  ================================================================
echo   [已拦截] 目标机器型号不是 TB323FU（Y700 五代）！
echo   实际读到：!MODEL!
echo   本工具只能刷 TB323FU，刷其他机型会变砖，请立即停止！
echo  ================================================================
exit /b 1
:sm_pass
echo  ================================================================
echo   [通过] 型号 TB323FU，可以继续后面的步骤。
echo  ================================================================
exit /b 0

rem ============================================================
rem  子过程：刷 088 整包
rem ============================================================
:sub_flash088
cls
call :banner
echo   [第 1 步 / 共 3 步]  刷 088 官方整包
echo  ----------------------------------------------------------------
echo   作用：彻底清空数据 + 重写 088 全部分区（含 userdata）
echo   耗时：5-8 分钟；中途不能拔线、不能断电、不能按键盘
echo.
call :find_official
if errorlevel 1 exit /b 1
set "IMG=!OFF!\image"
if not exist "!IMG!\multi_image_qti.mbn" ( echo [错误] 官方包 image 目录不完整 & exit /b 1 )
call :ask_port
if errorlevel 1 exit /b 1
call :sahara
if errorlevel 1 ( call :sahara_fail & exit /b 1 )
echo.
echo [2/2] fh_loader 写全部分区 + patch + 设置活动分区（最久的一步）...
"!OFF!\tool\fh_loader.exe" --port=\\.\!ProtNumber! ^
  --search_path="!IMG!" ^
  --sendxml=rawprogram_save_persist_unsparse0.xml,rawprogram1.xml,rawprogram2.xml,rawprogram3.xml,rawprogram4.xml,rawprogram5.xml ^
  --sendxml=patch0.xml,patch1.xml,patch2.xml,patch3.xml,patch4.xml,patch5.xml ^
  --setactivepartition=1 ^
  --memoryname=ufs ^
  --showpercentagecomplete ^
  --zlpawarehost=1 ^
  --noprompt ^
  --reset
if errorlevel 1 (
  echo.
  echo [失败] fh_loader 刷写 088 整包失败！请勿拔线，检查上方日志或重进 9008 重试。
  exit /b 1
)
echo.
echo  ================================================================
echo   必须出现  All Finished Successfully  才算成功
echo   平板会自动重启，首次开机 1-3 分钟，数据已清空，属正常。
echo.
echo   开机后要点：
echo    1) 千万别连 WiFi、别登账号（防系统自动更新把 root 冲掉）
echo    2) 若停在 Recovery 提示 Can't load Android system / Reason: fs_mgr_mount_all：
echo       音量键选 Factory data reset → 电源键确认格式化一次，重启即可；
echo       若进入普通 Recovery 菜单则选 Reboot system now
echo    3) 版本确认：设置 - 关于平板 - 版本号 = 2.0.12.088
echo   下一步：关机，按住音量+ 插线进 9008，选 [3]
echo  ================================================================
exit /b 0

rem ============================================================
rem  子过程：刷 root
rem ============================================================
:sub_root
cls
call :banner
echo   [第 2 步 / 共 3 步]  刷 root（init_boot_a + efisp）
echo  ----------------------------------------------------------------
echo   前置：第 1 步已完成，平板已能正常开机进 088 系统
echo   作用：只写 2 个分区，约 1 分钟
echo   注意：必须关机后重新进 9008，不要在系统里跑
echo.
if not exist "%RT%\y7005ksu.img" ( echo [错误] 缺少 "%RT%\y7005ksu.img" & exit /b 1 )
if not exist "%RT%\efisp_generic_nolog_nosn(1).efi" ( echo [错误] 缺少 efisp 文件 & exit /b 1 )
if not exist "%RT%\rawprogram4.xml" ( echo [错误] 缺少 "%RT%\rawprogram4.xml" & exit /b 1 )
call :find_official
if errorlevel 1 exit /b 1
set "IMG=!OFF!\image"
call :ask_port
if errorlevel 1 exit /b 1
call :sahara
if errorlevel 1 ( call :sahara_fail & exit /b 1 )
echo.
echo [2/2] 写入 init_boot_a（KSU 内核补丁）+ efisp（免黄字）...
"!OFF!\tool\fh_loader.exe" --port=\\.\!ProtNumber! ^
  --search_path="%RT%" ^
  --sendxml=rawprogram4.xml ^
  --memoryname=ufs ^
  --showpercentagecomplete ^
  --zlpawarehost=1 ^
  --noprompt ^
  --reset
if errorlevel 1 (
  echo.
  echo [失败] fh_loader 写入 root 失败！若重启异常，请进 9008 重刷菜单 [2] 恢复官方 088。
  exit /b 1
)
echo.
echo  ================================================================
echo   看到  All Finished Successfully  即写入成功，平板会自动重启。
echo   开机后检查：
echo    1) 屏幕底部不能有黄色小字（无字 = efisp 生效）
echo    2) 进系统装 04_tools\apks\KSU管理器.apk
echo    3) 打开显示「工作中 / LKM」= root 正常
echo    4) 立刻关闭系统自动更新（OTA 会丢 root）
echo   若开机卡 Recovery / 反复重启：重跑菜单 [2] 即可恢复官方 088
echo  ================================================================
exit /b 0

rem ============================================================
rem  子过程：验证
rem ============================================================
:sub_verify
cls
call :banner
echo   [第 3 步 / 共 3 步]  验证结果
echo  ----------------------------------------------------------------
echo   操作：平板已开机、USB 调试已授权，按回车开始。
echo.
set "DUMMY="
set /p "DUMMY=按回车开始验证 ..."
echo.
if not exist "%ADB%" ( echo [错误] 找不到 adb："%ADB%" & exit /b 1 )
echo [设备列表] 应出现一行 device，不能是 unauthorized / offline
"%ADB%" devices
echo.
echo [系统版本] 期望 ZUXOS_2.0.12.088_260610_PRC
"%ADB%" shell getprop ro.config.lgsi.fp.incremental
echo.
echo [内核] 088 官方应为 6.12.30-android16-5-g1750f757fabe-ab13938768-4k
"%ADB%" shell uname -r
echo.
echo [BL状态] flash.locked=1 = BL 仍锁（本工具不解锁 BL，正常）
"%ADB%" shell getprop ro.boot.flash.locked
"%ADB%" shell getprop ro.boot.verifiedbootstate
echo.
echo [root 内核模块] 出现 kernelsu ... Live = root 已加载
"%ADB%" shell cat /proc/modules | findstr /i kernelsu
echo.
echo [root 实测] 出现 uid=0(root) = 有 root
echo             （若报 su: not found，是 KSU 没给 adb shell 授权，不算失败，
echo               去 KSU 管理器 - 超级用户 里授权即可）
"%ADB%" shell su -c id
echo.
echo  ================================================================
echo   判定标准：
echo    1) 系统版本 = 2.0.12.088_260610_PRC
echo    2) 内核 = 6.12.30-android16-5-g1750f757fabe-ab13938768-4k
echo    3) /proc/modules 里有 kernelsu（KSU 管理器显示 工作中 / LKM）
echo    4) 开机屏幕底部没有黄色小字
echo   全中 = 088 + root + 免黄字，刷机成功
echo  ================================================================
if exist "%KIT%\04_tools\apks\KSU管理器.apk" (
  echo.
  set "INST_KSU="
  set /p "INST_KSU=是否立即通过 ADB 自动安装 KSU管理器.apk？[Y/N，默认 N]："
  if /i "!INST_KSU!"=="Y" (
    echo [安装] 正在安装 KSU管理器.apk ...
    "%ADB%" install -r "%KIT%\04_tools\apks\KSU管理器.apk"
  )
)
exit /b 0

rem ============================================================
rem  [6] 说明 / 救砖
rem ============================================================
:opt_help
cls
call :banner
echo   使用顺序（嫌麻烦直接选菜单 [5] 一键引导模式）：
echo     1) 跑 [1] 检查机型 —— 必须是 TB323FU
echo     2) 下载 088 官方包：看 03_088_official\00_下载说明_先看我.txt
echo        用 04_tools\ndm\NeatDM.exe 下载，用 7z_解压工具.exe 解压
echo        ★ 官方包 .7z 解压密码：FC(fv:SknR   （注意大小写和英文括号）
echo     3) 跑 [2] 刷 088：关机 — 按住音量+ — 插线 — 9008 — 输端口号
echo     4) 开机跳过 WiFi/账号，确认版本 2.0.12.088
echo     5) 再关机进 9008，跑 [3] 刷 root
echo     6) 开机看底部无黄字，装 KSU 管理器，跑 [4] 验证
echo.
echo   ----------------------------------------------------------------
echo   刷坏了怎么救（都能救回来）：
echo     * 任何一步报错：别拔线，重跑 [2] 刷 088 整包（全量恢复）
echo     * 刷完 root 开不了机 / 卡 Recovery / 反复重启：进 9008 重跑 [2]
echo     * 刷整包后停在 Recovery 提示 fs_mgr_mount_all：
echo       音量键选 Factory data reset → 电源键确认格式化一次后即可开机
echo     * 进入普通 Recovery 菜单：音量键选 Reboot system now，电源键确认
echo     * 电脑没认到 9008：换线换口；按住音量+再插线；
echo       电源+音量- 长按 15 秒强关再试；用 04_tools\紫罗兰工具箱 装驱动
echo     * 程序一闪就退：右键"以管理员身份运行"；不行就装运行库 exe
echo.
echo   ----------------------------------------------------------------
echo   root 之后必须守的规矩：
echo     1) 关闭系统自动更新（设置-系统更新），OTA 会覆盖 init_boot 丢 root
echo     2) 不要再刷官方整包（会连 root 一起刷掉）
echo     3) 不要恢复出厂设置（/data/adb 会被清空）
echo     4) 装模块前确认兼容 Android 16 / arm64
echo     5) 备份整个工具包，尤其 02_root_files 和 088 官方包
echo.
echo   ----------------------------------------------------------------
echo   风险提示：线刷有变砖风险；本工具全程走官方 EDL 流程，可用官方包刷回。
echo             代刷请让机主知情同意：数据会全部清空、root 后不能更新系统。
echo.
echo   作者：%AUTHOR%     %SLOGAN%
echo  ================================================================
goto :back_menu

rem ============================================================
rem 子过程
rem ============================================================
:find_official
set "OFF="
for /f "delims=" %%F in ('dir /b /s "%KIT%\03_088_official\QSaharaServer.exe" 2^>nul') do (
  if not defined OFF call :try_off_dir "%%~dpF.."
)
if defined OFF goto :fo_found

call :try_off_dir "%KIT%\..\TB323_ZUXOS_2.0.12.088_Tool"
if defined OFF goto :fo_found
call :try_off_dir "%KIT%\..\TB323_ZUXOS_2.0.12.088_Tool\TB323_ZUXOS_2.0.12.088_Tool"
if defined OFF goto :fo_found
for /d %%D in ("%KIT%\..\*088*") do (
  if not defined OFF call :try_off_dir "%%~fD"
  if not defined OFF call :try_off_dir "%%~fD\TB323_ZUXOS_2.0.12.088_Tool"
)
if defined OFF goto :fo_found

echo.
echo [提示] 没自动找到 088 官方包（03_088_official 及同级目录下找不到官方线刷包）
echo        如果还没解压：压缩包解压密码是  FC(fv:SknR
echo        请把解压出来的 TB323_ZUXOS_2.0.12.088_Tool 文件夹拖到本窗口后回车：
set "OFFIN="
set /p "OFFIN="
if not defined OFFIN ( echo [取消] 没有输入路径 & exit /b 1 )
set "OFFIN=!OFFIN:"=!"
if "!OFFIN!"=="" ( echo [取消] 没有输入路径 & exit /b 1 )
if "!OFFIN:~-1!"=="\" set "OFFIN=!OFFIN:~0,-1!"
call :try_off_dir "!OFFIN!"
if not defined OFF call :try_off_dir "!OFFIN!\TB323_ZUXOS_2.0.12.088_Tool"
if not defined OFF call :try_off_dir "!OFFIN!\TB323_ZUXOS_2.0.12.088_Tool\TB323_ZUXOS_2.0.12.088_Tool"
if not defined OFF (
  echo [错误] 该目录里没有完整的 image\multi_image_qti.mbn 与 tool\QSaharaServer.exe，请确认解压完整或拖对层级
  exit /b 1
)
:fo_found
if not exist "!OFF!\tool\QSaharaServer.exe" ( echo [错误] 缺少 QSaharaServer.exe & exit /b 1 )
if not exist "!OFF!\tool\fh_loader.exe" ( echo [错误] 缺少 fh_loader.exe & exit /b 1 )
echo [官方包] !OFF!
exit /b 0

:try_off_dir
if not exist "%~1\image\multi_image_qti.mbn" exit /b 0
if not exist "%~1\tool\QSaharaServer.exe" exit /b 0
if not exist "%~1\tool\fh_loader.exe" exit /b 0
pushd "%~1" 2>nul
if errorlevel 1 exit /b 0
set "OFF=!CD!"
popd
exit /b 0

:ask_port
echo.
echo   设备操作：完全关机 — 按住【音量+】不松开 — 插 USB 线，
echo   等设备管理器出现 Qualcomm HS-USB QDLoader 9008 (COMx) 再继续。
echo.
set "AUTO_LIST="
set "AUTO_FIRST="
set /a AUTO_CNT=0
for /f "delims=" %%P in ('powershell -NoProfile -Command "foreach($e in Get-CimInstance Win32_PnPEntity -EA 0){if($e.Name -like '*9008*' -or $e.Name -like '*QDLoader*'){if($e.Name -match 'COM\d+'){$matches[0]}}}" 2^>nul') do (
  set /a AUTO_CNT+=1
  if !AUTO_CNT! EQU 1 set "AUTO_FIRST=%%P"
  if defined AUTO_LIST ( set "AUTO_LIST=!AUTO_LIST! %%P" ) else ( set "AUTO_LIST=%%P" )
)
set "ProtNumber="
if !AUTO_CNT! EQU 1 (
  echo [自动探测] 已检测到 9008 端口：!AUTO_FIRST!
  set /p "ProtNumber=直接回车确认 !AUTO_FIRST!，或输入其他端口号："
  if not defined ProtNumber set "ProtNumber=!AUTO_FIRST!"
) else if !AUTO_CNT! GTR 1 (
  echo [自动探测] 检测到多个 9008 端口：!AUTO_LIST!
  set /p "ProtNumber=请输入目标 9008 端口号（例如 3 或 COM3）："
  if not defined ProtNumber ( echo [取消] 没有输入端口号 & exit /b 1 )
) else (
  echo [自动探测] 暂未检测到 9008 设备，确认已进 9008 后请手动输入。
  set /p "ProtNumber=输入 9008 端口号（只填数字即可，例如 3）："
  if not defined ProtNumber ( echo [取消] 没有输入端口号 & exit /b 1 )
)
set "ProtNumber=!ProtNumber: =!"
if "!ProtNumber!"=="" ( echo [取消] 没有输入端口号 & exit /b 1 )
echo(!ProtNumber!| findstr /r "^[0-9][0-9]*$" >nul && set "ProtNumber=COM!ProtNumber!"
echo(!ProtNumber!| findstr /i /r "^COM[0-9][0-9]*$" >nul
if errorlevel 1 (
  echo [错误] 端口号格式无效："!ProtNumber!"（请填写纯数字如 3，或 COM3）
  exit /b 1
)
if /i "!ProtNumber:~0,3!"=="com" set "ProtNumber=COM!ProtNumber:~3!"
echo [端口] !ProtNumber!
exit /b 0

:sahara
echo.
echo [1/2] Sahara 引导（约 10-30 秒）...
pushd "!IMG!" 2>nul
if errorlevel 1 (
  echo [错误] 无法进入官方包 image 目录："!IMG!"
  exit /b 1
)
"!OFF!\tool\QSaharaServer.exe" -p \\.\!ProtNumber! ^
  -s 36:multi_image_qti.mbn ^
  -s 37:multi_image.mbn ^
  -s 21:xbl_sc.elf ^
  -s 60:signed_firmware_soc_view.elf ^
  -s 59:sequencer_ram.elf ^
  -s 61:tme_config.elf ^
  -s 13:prog_firehose_ddr.elf ^
  -s 38:xbl_config_devprg.elf ^
  -b .\
set "SAH_RC=!errorlevel!"
popd
if !SAH_RC! NEQ 0 exit /b 1
exit /b 0

:sahara_fail
echo.
echo [失败] Sahara 引导失败。请检查：
echo   1) 平板是否真的在 9008（设备管理器有没有 QDLoader 9008）
echo   2) 端口号是否填对
echo   3) 数据线是否插机身长边那个口
echo   4) 驱动是否正常（可用 04_tools\紫罗兰工具箱 安装）
exit /b 0

:back_menu
echo.
set "DUMMY="
set /p "DUMMY=按回车返回主菜单 ..."
goto :menu

:payload_missing
cls
call :banner
echo   [错误] 工具包不完整：
if not exist "%RT%\y7005ksu.img" echo         缺少 "%RT%\y7005ksu.img"
if not exist "%ADB%" echo         缺少 "%ADB%"
echo   请把整个 Y700五代免解BL_ROOT工具包 文件夹完整拷贝过来再运行。
echo.
pause
exit /b 1

:bye
cls
call :banner
echo   已退出。感谢使用！
echo.
echo   作者：%AUTHOR%
echo   %SLOGAN%
echo   %COPYRIGHT%
echo   如果本工具帮到你，欢迎在闲鱼给个好评：菠萝味的鱼
echo.
echo   免责声明：本程序按"现状"提供，不附带任何担保。使用本程序造成的
echo   数据丢失、设备损坏或其他任何后果，由使用者自行承担。
echo.
pause
exit /b 0
