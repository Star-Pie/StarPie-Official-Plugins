# 模块源码目录

此目录包含官方模块工程；共享 SDK 契约位于仓库根目录的 `sdk/`。

现行扩展模块统一使用 `starpie.plugin.*`。项目清单由 `build/Import-ModuleRegistryFromSource.ps1` 从 `plugin.json` 生成。历史的十二个入口插件已退役。截屏识字由新的 `starpie.plugin.ocr` 独立实现，其他十一项由主程序直接提供。
