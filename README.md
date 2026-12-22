# FieldKit · 战地 1 离线模组管理器

**第一作者　GPT-6.3 Astra**　　**联合作者　开个玩啸（B 站）**

## 0.6.0 R2 预览版

**[下载 Windows x64 便携版](https://github.com/poster6/FieldKit/releases/download/v0.6.0-preview-r2/FieldKit-0.6.0-preview-r2-win-x64.zip)**　·　[更新说明与校验文件](https://github.com/poster6/FieldKit/releases/tag/v0.6.0-preview-r2)　·　[使用说明](使用说明.txt)

完整解压后打开 `FieldKit.exe`。GitHub 的 Source code 压缩包供编译使用。此预览版已通过隔离测试，启动流程使用模拟调用，尚未验证进入实际对局。

![离线人机页示例，使用演示模组库](docs/离线人机界面示例.png)

选择 **离线人机 → 启动单人离线** 可以从 FieldKit 调用配套的 BF1BOT AI Patch。首次安装仍需从作者取得 MSK 并在作者控制台确认导入。原游戏资源无需 Frosty，加载 .fbmod 时可自动构建 ModData。

## 特别致谢

感谢 [bili_19547018715](https://space.bilibili.com/519603070) 制作 MSK 离线人机模组，让玩家能在战地 1 里体验单人对局。感谢 [林-hanhan](https://space.bilibili.com/456388089) 开发 [BF1BOT AI Patch](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize) 和参数控制台，改进人机行为和对局设置。两项作品均由原作者独立制作和维护。

从「在线发现 → 搜索并检查更新 → 组件」查看版本。点击「查看核查记录」了解各来源的访问情况。未能核实版本时请到作者动态确认。

## 单人离线

1. 使用 Windows 10 / 11 x64、.NET Framework 4.8 和完整的本地游戏。备份重要配置及存档。退出游戏、旧控制台和 Frosty。完整解压后打开 FieldKit.exe，确认游戏位置或选择 bf1.exe。
2. 打开「离线人机」核对组件。新用户可通过 [MSK 作者动态](https://space.bilibili.com/519603070/dynamic) 和 [AI 作者动态](https://space.bilibili.com/456388089/dynamic) 核对版本、来源与使用条件。没有配套 MSK 时无法直接进入对局。
3. 按下表选择配套控制台。向导可打开作者控制台，在「高级与日志 → 原版离线模组导入」由玩家核对并导入 MSK。请关闭控制台再点「重新检测」。如果遇到安全警报，请停止并核实，不要关闭安全防护。
4. 勾选「加载 FieldKit 方案」可按本地勾选构建并启动。也可仅用原游戏资源。确认第三方运行提示后，向导将调用控制台，按需准备单人环境，提交单人启动请求。留在该页可等待窗口检测。

| 已核对组合 | 控制台来源 |
| --- | --- |
| MSK Alpha 0.5.1 | AI Patch 0.8.1 开发版。识别已安装目录，或选择经核对的原 ZIP。 |
| MSK Alpha 0.4 | AI Patch 0.7.9 公开版。经确认可从 [作者 GitHub 发布页](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/tag/v0.7.9) 下载。 |

只接受已核对的具体构建。哈希匹配无法证明安全性。不同版本存档可能不兼容，请勿为了适配控制台而降级。具体边界和验证情况见 [使用说明](使用说明.txt)。

## 单独部署本地模组

1. 准备 Windows 10 / 11 x64、.NET Framework 4.8、可写的本地 NTFS 游戏目录。关闭游戏和 Frosty，先备份重要文件。
2. 完整解压便携包并打开 `FieldKit.exe`。新用户确认自动找到的游戏，或选择 bf1.exe。已有有效 Frosty 配置的用户可以继续使用原库。
3. 没有启用项时点击「一键部署」选择可信的 BF1 Frosty v5 .fbmod。空库也能识别程序旁 Mods 文件夹。已有启用项时请先核对列表、顺序与冲突。
4. 确认后首次自动获取 [Frosty 1.0.6.3](https://github.com/CadeEvs/FrostyToolsuite/releases/tag/v1.0.6.3) 并核对 SHA-256。断网时可把原始 FrostyModManager.zip 放在程序旁。程序只使用必要组件，不运行原管理器。
5. 在「离线人机」选择加载 FieldKit 方案。资源生成成功并不保证游戏已加载。请勿在线使用。
6. 需要回退资源时，在「工具与备份」选择「切换到上一次部署的资源」。配置备份和资源回退相互独立。详情见 [使用说明](使用说明.txt)。

## 能做什么

| 操作 | 说明 |
| --- | --- |
| 管理本地模组 | 搜索、拖入、启用和排序。新导入的本地模组默认关闭。 |
| 检查资源冲突 | 对比已启用模组的同名资源，查看内容差异并导出报告。没有检测到冲突仍需进游戏验证。 |
| 备份与恢复 | 保存前备份方案配置。在「工具与备份」预览同名方案，确认保存后才写入。备份不含模组文件或游戏存档。 |
| 查找更新 | 从公开来源和 B 站作者动态核对发布版本与适配版本。无结果或访问受限时，请查看原文。 |
| 下载与导入 | 有摘要的受支持 GitHub 附件可校验下载。符合条件的 Frosty v5 模组可以导入并新建方案。工具或混合包只保留原包，网盘分享请前往作者原页。 |
| 调整界面 | 可选「西线暮色」或「松林晨光」，分别控制音效和动效。 |

## 账号与隐私

本地管理可断网使用，基础查新无需 AI 订阅。B 站独立登录窗口需要 Microsoft Edge WebView2 运行时，遇到验证请按官网提示操作。使用 Codex CLI、DeepSeek 或兼容 API 分析公开条目时，可能消耗账号额度。自动查新默认关闭。

反馈问题请注明版本、操作步骤和错误提示。请勿提交 API 密钥、Cookie、个人配置、完整日志或带真实路径的截图。

## 从源码构建

在装有 .NET 8 SDK 和 .NET Framework 4.8 的 Windows x64 环境下，保留仓库根目录的 WebView2 依赖，在 PowerShell 中运行 `.\build.ps1 -Archive .\FrostyModManager.zip`。生成的 `FieldKit.exe` 位于仓库根目录。正式构建不启用测试入口。

## 说明

玩家自制的非官方工具，仅供《战地 1》离线使用。轻量包不含游戏、上游运行库压缩包、离线人机组件、AI 补丁或第三方模组。构建器修改自 FrostyToolsuite，源代码、改动记录和 GPL v3 许可见 [builder](builder/README.md)。程序未经数字签名，请核对来源与 SHA-256。遇到安全软件警告时请先暂停并核实。

署名与第三方组件信息见 [AUTHORS.txt](AUTHORS.txt)。微软 WebView2 组件的[许可](third-party/WebView2/LICENSE.txt)与[声明](third-party/WebView2/NOTICE.txt)随包提供，仅适用于相应第三方组件。
