# ICS STM32H743XIH6 Core Board V1.1 (`ics-stm32h743xi`)

原理图存档：[SCH_STM32H743XIH6_Core_Board_V1.1_2025-09-23.pdf](doc/SCH_STM32H743XIH6_Core_Board_V1.1_2025-09-23.pdf)（东莞市慧勤智远科技有限公司，2025-09-23，共 6 页）

> **当前状态**：**已全链路就位（Ready for Hardware Bring-Up）**。`STM32H743XIH6` SoC 模型（Rev V 480 MHz `LdoOnly`、MPU R6/R14 256 KB + 32 KB `D2_SRAM12`/`D2_SRAM3` 1:1 窗口、FMC Bank 2 32-bit SDRAM、`Stm32H7Pll3Solver` 自动跨板时钟求解）、`OS_FAMILY_DISPLAY` 内核显示族、`stm32h7_ltdc` 驱动、完整 [`devicetree/board.cs`](devicetree/board.cs) 与 NSH 验证工具 `display_test`（`apps/testing/typed_display_test`）均已完成编译链接验证。设计规范见 `nuttx/Documentation/design/typed-driver-framework/designs/display-ltdc.md`。

---

## 1. 核心芯片与电源/时钟摘要

| 项目 | 硬件事实（原理图核验） |
| --- | --- |
| **MCU** | `STM32H743XIH6`（TFBGA240+25，Rev V，480 MHz Cortex-M7） |
| **片上 Flash** | 2 MB Dual-Bank（`0x08000000`，128 KB 扇区） |
| **片上 RAM（共 1 MB）** | ITCM 64 KB (`0x00000000`) / DTCM 128 KB (`0x20000000`) / AXI SRAM 512 KB (`0x24000000`) / D2 SRAM1+2+3 288 KB (`0x30000000`) / D3 SRAM4 64 KB (`0x38000000`) / Backup SRAM 4 KB (`0x38800000`) |
| **高速晶振 HSE (`Y1`)** | **25 MHz**（`PH0-OSC_IN` / `PH1-OSC_OUT`，22 pF） |
| **低速晶振 LSE (`Y2`)** | **32.768 kHz**（`PC14-OSC32_IN` / `PC15-OSC32_OUT`，6 pF） |
| **核心供电** | `SYS_5V` → `U7 RT8097CHGB` → `SYS_3.3V`；`U9 RT9013-18GB` → `MCU_1.8V` 经 `FB10` 供 **`VDDLDO`**（`FB11 NC`，无 SMPS，需配置 `PWR_LDO_SUPPLY`）；`U8 RT9013-33GB` → `CAM_3.3V` |
| **调试接口** | `SWD`（`PA13` SWDIO / `PA14` SWCLK）；`COM` Type-C + `U6 CH340X` → `USART1`（`PA9` TX / `PA10` RX，带 `NRST`/`BOOT0` 自动下载电路） |

---

## 2. 板载核心外设与引脚映射表

### 2.1 24-bit RGB888 LTDC 显示屏接口（`LCD1` 40-pin FPC，5 V 供电）
- **Red (`R0..R7`, AF14)**：`PI15`, `PJ0`, `PJ1`, `PJ2`, `PJ3`, `PJ4`, `PJ5`, `PJ6`
- **Green (`G0..G7`, AF14)**：`PJ7`, `PJ8`, `PJ9`, `PJ10`, `PJ11`, `PK0`, `PK1`, `PK2`
- **Blue (`B0..B7`, AF14)**：`PJ12`, `PJ13`, `PJ14`, `PJ15`, `PK3`, `PK4`, `PK5`, `PK6`
- **同步与像素时钟（AF14）**：`LCD_PCLK = PI14`、`LCD_HSYNC = PI12`、`LCD_VSYNC = PI13`、`LCD_DEN = PK7`
- **背光与复位**：`BL_CTR = PB0`（支持 `TIM3_CH3` PWM 调光或 GPIO 开关）、`LCD_RST = PH5`
- **触摸复用脚（`LCD1` 与 `LCD2` 共用，CTP/RTP 二选一）**：
  - 电容触摸（CTP）：`I2C2_SCL = PB10`、`I2C2_SDA = PB11`、`CTP-INT = PB5`、`CTP-RST = PB12`
  - 电阻触摸（RTP）：`SCK = PB10`、`MOSI = PB11`、`MISO = PB13`、`CS = PB12`、`PEN = PB5`

### 2.2 备用 SPI 显示屏接口（`LCD2` 20-pin FPC）
- `SPI4`：`SCK = PE2`、`CS = PE4`、`MISO = PE5`、`MOSI = PE6`
- 控制脚：`LCD_DC = PC3`、`LCD_RST = PH5`、`BL_CTR = PB0`（与 `LCD1` 共用复位、背光及触摸引脚）

### 2.3 外部 32-bit 32 MB SDRAM（`U2 IS42S32800J-7BLI` — FMC Bank 2 `0xD0000000`）
- **片选与时钟使能**：**`FMC_SDNE1 = PH6`、`FMC_SDCKE1 = PH7`**（Bank 2，基址 `0xD0000000`，32 MB = 8M × 32-bit，12-bit Row / 9-bit Col / 4 Internal Banks，CL=2 @ 100 MHz / CL=3 @ 143 MHz）
- **控制线**：`SDCLK = PG8`、`SDNWE = PC0`、`SDNRAS = PF11`、`SDNCAS = PG15`、`BA0 = PG4`、`BA1 = PG5`
- **字节掩码**：`NBL0 = PE0`、`NBL1 = PE1`、`NBL2 = PI4`、`NBL3 = PI5`
- **地址线 (`A0..A11`)**：`PF0..PF5`, `PF12..PF15`, `PG0..PG1`
- **32-bit 数据线 (`D0..D31`)**：`PD14..15`, `PD0..1`, `PE7..15`, `PD8..10`, `PH8..15`, `PI0..3`, `PI6..7`, `PI9..10`

### 2.4 双路存储与片外器件
- **双 Bank QSPI NOR Flash（`U3 + U4`：2 × `W25Q256JVEIQ` = 64 MB Dual-Flash）**：
  - 共用 `QSPI_CS = PG6`、`QSPI_CLK = PF10`（经 `R39`/`R40` 33 Ω）
  - Bank 1：`IO0..IO3 = PF8, PF9, PF7, PF6`；Bank 2：`IO0..IO3 = PH2, PH3, PG9, PG14`
- **Micro SD 卡（`SDMMC1`）**：`CK = PC12`、`CMD = PD2`、`D0..D3 = PC8..PC11`（无 CD 机械检测脚）
- **4 Gb SD NAND（`U5 XCZSDNAND4GAS`，`SDMMC2`）**：`CK = PC1`、`CMD = PA0`、`D0..D3 = PB14, PB15, PB3, PB4`
- **I2C EEPROM（`U10 BL24C16F`，2 KB）**：`I2C4_SCL = PD12`、`I2C4_SDA = PD13`（板载 2.2 kΩ 上拉，`WP = GND`）
- **DCMI 摄像头（18-pin `CAMERA`，`CAM_3.3V`）**：`D0..D7 = PC6, PC7, PC8, PC9, PC11, PB6, PB8, PB9`（注意 `PC8/PC9/PC11` 与 `SDMMC1` 复用冲突，不可同开）、`HSYNC = PA4`、`VSYNC = PB7`、`PIXCLK = PA6`、`SCL = PD11`、`SDA = PG3`、`RST = PI8`、`PDWN = PG7`、`LED_EN = PG2`
- **USB OTG FS（`USB` Type-C）**：`PA11 (DM)` / `PA12 (DP)`
- **按键与 RGB LED**：`KEY0 = PA8`（低有效）、`WKUP = PA2`（低有效）；`LED` 共阳 RGB（红常亮电源灯，`LED0 = PA3` 绿低有效、`LED1 = PB1` 蓝低有效）

---

## 3. 配套 7 英寸 RGB 电容触摸屏规格（`WKS70WSV078-WCT`）

完整屏厂资料存档于 [`doc/WKS70WSV078-WCT/`](doc/WKS70WSV078-WCT/)（含 `WKS70WSV078-WCT_SPEC_V0.0.pdf`、`FT5446U`、`HX8282-A`、`HX8696-A`、结构图与参考工程）。

| 项目 | 参数（规格书实测核验） |
| --- | --- |
| **型号与尺寸** | `WKS70WSV078-WCT`，7.0 英寸 IPS，1024 × 600（Normally Black，350 cd/m²，全视角） |
| **显示接口** | 40-pin `LCD1` 24-bit RGB888（`R0..R7` / `G0..G7` / `B0..B7` + `DCLK` / `HSYNC` / `VSYNC` / `DEN`，`LCD_RST` 屏端 NC） |
| **像素时钟 (`PCLK`)** | Min `40.8 MHz` / **Typ `51.2 MHz`** / Max `67.2 MHz`（`1344 × 635 × 60 Hz = 51.2064 MHz`） |
| **水平时序（HX8282）** | `Active = 1024`，`Thbp`（含 `Thw`）= `160`（推荐 `HSW = 20`, `HBP = 140`），`HFP = 160`（16..216），`Total = 1344` |
| **垂直时序（HX8696）** | `Active = 600`，`Tvbp`（含 `Tvw`）= `23`（推荐 `VSH = 3`, `VBP = 20`），`VFP = 12`（1..127），`Total = 635` |
| **背光驱动 (`MP3202DJ`)** | 5 V 输入 / 140 mA（7×3=21 LED），`BL_CTR` (`PB0`) 经 10 kΩ/4.7 kΩ 分压下拉，**高有效**，支持 GPIO 开关或 PWM 调光 |
| **电容触摸 (CTP)** | **FocalTech `FT5446U`**（5 点触控，`1024 × 600`，20~100 Hz，3.3 V），`I2C2` (`PB10/PB11`) + `CTP_INT = PB5` + `CTP_RST = PB12`（低有效） |
| **LTDC 带宽评估** | 1024×600 @ 60 Hz (`51.2 MHz` PCLK)：RGB565 = `102.4 MB/s`、RGB888 = `153.6 MB/s`（32-bit SDRAM @ 100 MHz 持续带宽 ~260 MB/s，完全满足） |

---

## 4. 板包目录结构（纯声明式板包）

本板属于 `modules/ICS` 包（版本继承自 `modules/ICS/csconfig-package.json`），遵循极简纯声明式板包约定——**零 `CMakeLists.txt`、零板级链接脚本**，默认自动复用 `ST.stm32h7` 共享链接脚本与上游架构工具链，无手写板级打包或工具链脚本：

| 路径 | 职责 |
| --- | --- |
| [`module.json`](module.json) | 规范模块身份（`id: "ICS.stm32h743xi"`、`kind: "board"`）与最小直接依赖声明（`ST.stm32h7`、`Memory.w25qxx`、`Memory.at24cxx`、`Panels.presets`、`Panels.gt9xx`） |
| [`devicetree/board.cs`](devicetree/board.cs) | 主板 C# 硬件描述（`STM32H743XIH6`、`WKS70WSV078-WCT` LTDC、32-bit Bank 2 SDRAM、Dual-Flash QSPI NOR、片内 Bank 2 DTB Flash `dtb_flash`、I2C4 `BL24C16F` EEPROM `eeprom0`、TRNG `rng0`、CRC、IWDG/WWDG、RTC、TIM3/PB0 PWM 背光、USART1、I2C2/4、SDMMC1/2、USB2_OTG_FS、GPIO）与固件级声明 |
| [`configs/nsh.csconfig`](configs/nsh.csconfig) | 原生 JSON 板级软件策略默认基线（`kind: "baseline"`，已启用 `display_test` 等强类型测试套件） |
| [`native/include/board.h`](native/include/board.h) | 板级公开头文件 |
| [`doc/`](doc/) | 原理图与 7 英寸 RGB 电容触摸屏原厂规格存档 |

---

## 5. 编译与实板验证命令（`display_test`）

```powershell
# 完整编译 STM32H743XIH6 固件与 DTB
cmake -S . -B build-h743 -G Ninja -DBOARD=ics-stm32h743xi
cmake --build build-h743
```

烧录后可通过 NSH 执行 `display_test` 验证 7 英寸 `WKS70WSV078-WCT`（1024×600 RGB888）与 `BL_CTR (PB0)` PWM 背光：

```text
nsh> display_test info               # 查看分辨率、刷新率、像素时钟、格式、能力与运行计数器
nsh> display_test bars               # 分配原生帧缓冲绘制 8 色阶 SMPTE 彩条 + 边框并点亮屏幕
nsh> display_test bars pad           # 包装 +64 B 填充步长 SDRAM 缓冲验证自定义 CFBLR 扫描
nsh> display_test flip 120           # 双缓冲 SYNC 无撕裂 VSync 翻页动画（默认 120 帧）与实测 FPS
nsh> display_test flip 120 async     # 三缓冲 ASYNC 邮箱模式翻页基准与丢帧/Underrun 统计
nsh> display_test bl 50              # 设置背光亮度（0..100%，映射为 0..1_000_000 ppm）
nsh> display_test standby            # 熄灭背光进入待机态（保持帧缓冲状态）
nsh> display_test on                 # 恢复点亮扫描
nsh> display_test off                # 确定性静默停机并释放会话与临时 SDRAM 堆
```

其他已接入片上与片外器件的实板 NSH 验证命令：

```text
# I2C4 板载 U10 BL24C16F 2 KB EEPROM（别名 eeprom）
nsh> mtd_test -d eeprom info         # 核对 total_bytes=2048 (2 KB), erase/page=16 B, NO_ERASE=yes
nsh> mtd_test -d eeprom rw           # 末页擦除 -> 写入 -> 回读校验
nsh> mtd_test -d eeprom unaligned    # 0x7E0..0x7FF 窗口跨页非对齐写与左右哨兵保护
nsh> mtd_test -d eeprom overwrite    # 免擦直接覆写跨 0x56/0x57 256 B 块边界

# 片内 Bank 2 Sector 7 (0x081E0000, 128 KB) DTB 分区（别名 dtb，真 Dual-Bank RWW）
nsh> mtd_test -d dtb info            # 核对 total_bytes=131072 (128 KB), page=32 B, XIP=yes
nsh> dtb_tool status                 # 查看当前活动 DTB 与片内 DTB 分区校验状态
nsh> dtb_tool restore-default        # RAM 预验 -> 擦除 -> 反序提交（Commit-Word-Last）-> 双复验
nsh> dtb_tool erase                  # 清空外部 DTB 分区并回退至内嵌默认 DTB

# 片上硬件真随机数发生器 TRNG（别名 rng）
nsh> rng_test info                   # 查看能力位与 RNG 内核时钟
nsh> rng_test all                    # 完整校验非对齐提取、NIST 统计健康检测与并发/时钟停泊
```

