# FieldKit · 战地 1 离线模组管理器

**第一作者　GPT-6.3 Astra**　　**联合作者　开个玩啸（B 站）**

今天用步枪，明天换霰弹枪？把常用的模组和加载顺序各存成一套 Frosty 方案。FieldKit 可以帮你整理本地模组、查看哪些资源被重复修改，也能在调整前备份配置。

**[下载 Windows x64 便携版](https://github.com/poster6/FieldKit/releases/download/v0.4.2/FieldKit-0.4.2-win-x64.zip)**　·　[0.4.2 预览版与校验文件](https://github.com/poster6/FieldKit/releases/tag/v0.4.2)　·　[使用说明](使用说明.txt)　·　[反馈问题](https://github.com/poster6/FieldKit/issues)

![FieldKit 的本地模组与方案检查界面，使用隔离演示库](docs/fieldkit.png)

## 第一次使用

1. 准备 Windows 10 / 11 x64、.NET Framework 4.8 和 Frosty Mod Manager。建议用 Frosty 1.0.6.3。先备份自己的配置和重要文件。
2. 在游戏目录下的 FrostyModManager 中配置 Battlefield 1，保存至少一套方案，再关闭游戏与 Frosty。模组库应在 `FrostyModManager\Mods\bf1`。
3. 完整解压 **FieldKit-0.4.2-win-x64.zip**，保留三个 DLL 和许可文件，双击 `FieldKit.exe`。GitHub 自动生成的 Source code 压缩包仅供编译。
4. 选择要编辑的方案。导入可信的 `.fbmod` 后，勾选启用、调整顺序，查看「待检查」。想保留原搭配，点「另存为」。
5. 关闭 FieldKit，回到 Frosty 选中同名方案，重新构建 ModData，再进入离线游戏验证。

## 能做什么

| 操作 | 说明 |
| --- | --- |
| 管理本地模组 | 搜索、拖入、启用和排序。新导入的本地模组默认关闭。 |
| 检查资源冲突 | 对比已启用模组的同名资源，查看内容差异并导出报告。没有检测到冲突仍需进游戏验证。 |
| 备份与恢复 | 保存前备份 Frosty 配置。在「工具与备份」预览同名方案，确认保存后才写入。备份不含模组文件或游戏存档。 |
| 查找更新 | 从公开来源和 B 站作者动态核对发布版本与适配版本。无结果或访问受限时，请查看原文。 |
| 下载与导入 | 有摘要的受支持 GitHub 附件可校验下载。符合条件的 Frosty v5 模组可以导入并新建方案。工具或混合包只保留原包，网盘分享请前往作者原页。 |
| 调整界面 | 可选「西线暮色」或「松林晨光」，分别控制音效和动效。 |

## 账号与隐私

本地管理可断网使用，基础查新无需 AI 订阅。B 站独立登录窗口需要 Microsoft Edge WebView2 运行时，遇到验证请按官网提示操作。使用 Codex CLI、DeepSeek 或兼容 API 分析公开条目时，可能消耗账号额度。自动查新默认关闭。

反馈问题请注明版本、操作步骤和错误提示。请勿提交 API 密钥、Cookie、个人配置、完整日志或带真实路径的截图。

## 从源码构建

在装有 .NET 8 SDK 和 .NET Framework 4.8 的 Windows x64 环境下，保留仓库根目录的 WebView2 依赖，在 PowerShell 中运行 `.\src\build.ps1`。生成的 `FieldKit.exe` 位于仓库根目录。正式构建不启用测试入口。

## 说明

玩家自制的非官方工具，仅供《战地 1》离线使用。发行包不含游戏、Frosty、离线人机组件、AI 补丁或第三方模组。程序未经数字签名，请核对来源与 SHA-256。遇到安全软件警告时请先暂停并核实。

署名与第三方组件信息见 [AUTHORS.txt](AUTHORS.txt)。微软 WebView2 组件的[许可](third-party/WebView2/LICENSE.txt)与[声明](third-party/WebView2/NOTICE.txt)随包提供，仅适用于相应第三方组件。
