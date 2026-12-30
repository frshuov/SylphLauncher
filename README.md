# Sylph Launcher

用 C# 和 Avalonia 编写的 Minecraft Java 版桌面启动器，正在开发中。

可以浏览正式版、快照和历史版本，下载或修复游戏，自动安装匹配的 Java。支持 Fabric、Quilt、Forge 和 NeoForge。开启版本隔离后，各版本的存档、模组和配置保存在游戏目录下的 `instances` 中。

## 运行

安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，在仓库根目录执行

```sh
dotnet run --project SylphLauncher.Desktop
```

微软登录需要在设置中填写桌面应用的客户端 ID，回调地址为 `http://localhost`。应用须通过 [Minecraft Java 版服务审核](https://aka.ms/mce-reviewappid)。当前开发版没有内置获批的 ID。

安装和启动逻辑在 `SylphLauncher.Core`，桌面界面在 `SylphLauncher.Desktop`。

## 许可

Sylph Launcher 采用 [MIT 许可证](LICENSE)。游戏文件不随启动器分发。

NOT AN OFFICIAL MINECRAFT PRODUCT. NOT APPROVED BY OR ASSOCIATED WITH MOJANG OR MICROSOFT.
