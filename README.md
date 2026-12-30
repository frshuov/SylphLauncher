# Sylph Launcher

用 C# 和 Avalonia 编写的 Minecraft Java 版桌面启动器，正在开发中。

在「游戏」中选择版本，启动时会补齐游戏文件和匹配的 Java。可安装 Fabric、Quilt、Forge 和 NeoForge，也可以单独下载所选版本的官方服务端。

- 安装配置可以固定版本或跟随最新正式版、快照。各配置可以独立指定实例目录、Java、内存和启动参数。
- 支持切换微软账号、收藏和预览皮肤、切换披风。快速启动可直接进入最近游玩的存档、服务器和 Realms。
- 「新闻与更新」可查看游戏新闻及 Java 版更新日志。启动异常时可在「游戏日志」中查看 Java 输出。

## 运行

安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，在仓库根目录执行

```sh
dotnet run --project SylphLauncher.Desktop
```

在设置中填写桌面应用的客户端 ID，回调地址为 `http://localhost`。当前开发版没有内置通过 [Minecraft Java 版服务审核](https://aka.ms/mce-reviewappid) 的 ID。没有获批的 ID 时，仍可管理版本、安装配置和本地皮肤。

登录在系统浏览器中完成。凭据由 MSAL 使用系统安全存储缓存。完整游戏需要验证 Java 版权益。离线游玩仅限本机已验证的账号，有效期截至上次 Minecraft 会话到期。

安装和启动逻辑在 `SylphLauncher.Core`，桌面界面在 `SylphLauncher.Desktop`。运行 `dotnet test` 执行本地测试，运行 `dotnet run --project SylphLauncher.Tests -- -explicit only` 单独检查 Mojang 公开接口。

## 许可

Sylph Launcher 采用 [MIT 许可证](LICENSE)。游戏文件不随启动器分发。

NOT AN OFFICIAL MINECRAFT PRODUCT. NOT APPROVED BY OR ASSOCIATED WITH MOJANG OR MICROSOFT.
