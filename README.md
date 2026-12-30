# Sylph Launcher

用 C# 和 Avalonia 编写的 Minecraft Java 版桌面启动器，正在开发中。

在「下载游戏」中搜索版本，安装原版或 Fabric、Quilt、Forge、NeoForge。启动器会补齐游戏文件和匹配的 Java，也可以单独下载服务端。在「本地版本」中切换、修复、归档或恢复游戏。

- 首次运行会检测官方启动器的 `.minecraft`。检测到 `launcher_profiles.json` 时，默认启用官方启动器兼容模式，读取官方配置、版本和 profile 游戏目录。账号令牌保留在官方文件中，Sylph 不读取或上传它们。
- 「Sylph 实例模式」会为每个实例建立独立的 `instances/<实例 ID>/minecraft` 目录，强制隔离版本、存档、模组和配置。切换到该模式后，新安装的文件不会写入官方目录。
- 实例库按全部、整合包、服务器和自定义分类，支持搜索、排序、分组、复制、删除、切换和打开实例目录。可以直接导入已有 `.minecraft` 目录，也可以导入 Modrinth `.mrpack` 或 ZIP。
- 实例详情按概览、内容、文件、世界、截图和日志组织。整合包实例保留来源关联，解除关联后才允许单独修改模组。世界页支持跨实例查看、备份、恢复、删除和打开存档目录，截图页支持跨实例浏览。
- 下载页可搜索 Modrinth 模组，按当前版本和加载器筛选，下载后校验文件哈希再安装。
- 「启动器设置」默认使用官方源。可选 [BMCLAPI](https://bmclapidoc.bangbang93.com/) 优先，支持的文件按原站提供的校验值验证，失败时回退原站。版本清单和账号请求不走镜像。
- 安装配置可以固定版本或跟随最新正式版、快照。各配置可以独立指定实例目录、Java、内存和启动参数。支持启停本地模组和备份存档。
- 下载页保存最近 100 条安装、修复、服务端和内容下载记录。
- 支持切换微软账号、收藏和预览皮肤、切换披风。快速启动可直接进入最近游玩的存档、服务器和 Realms。
- 「新闻与更新」可查看游戏新闻及 Java 版更新日志。启动异常时可在「游戏日志」中查看 Java 输出。

## 运行

安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，在仓库根目录执行

```sh
dotnet run --project SylphLauncher.Desktop
```

在「账号管理」中填写桌面应用的客户端 ID，回调地址为 `http://localhost`。当前开发版没有内置通过 [Minecraft Java 版服务审核](https://aka.ms/mce-reviewappid) 的 ID。没有获批的 ID 时，仍可管理版本、安装配置和本地皮肤。

登录在系统浏览器中完成。凭据由 MSAL 使用系统安全存储缓存。完整游戏需要验证 Java 版权益。离线游玩仅限本机已验证的账号，有效期截至上次 Minecraft 会话到期。

安装和启动逻辑在 `SylphLauncher.Core`，桌面界面在 `SylphLauncher.Desktop`。运行 `dotnet test` 执行本地测试，运行 `dotnet run --project SylphLauncher.Tests -- -explicit only` 单独检查 Mojang 公开接口。

当前内容中心使用 Modrinth 公共接口和 CDN 校验下载。CurseForge、跨设备同步、世界 NBT 编辑器和 Studio 文件编辑器尚未接入，因此界面不会把这些能力伪装成已完成状态。

## 许可

Sylph Launcher 采用 [MIT 许可证](LICENSE)。游戏文件不随启动器分发。

NOT AN OFFICIAL MINECRAFT PRODUCT. NOT APPROVED BY OR ASSOCIATED WITH MOJANG OR MICROSOFT.
