# Official Module Contract

## Module metadata and generated registry

Every official module is declared in src/**/plugin.json. CI generates a temporary registry from those manifests for build and release selection.

Required fields:

- `id`: stable module ID; use `starpie.plugin.*` for official extensions;
- `name`: display name used by build and release output;
- `project`: relative path to the module `.csproj`;
- `assembly`: expected output DLL name;
- `targetFramework`: expected output target framework;
- `version`: module package version;
- `pluginId`: runtime plugin ID written to `plugin.json`;
- `contributionId`: action contribution ID implemented by the module;
- All action contributions use `Type="Plugin"`. A manifest cannot redirect a native host action.
- `capabilities`: declared host capabilities;
- `releaseDirectory`: logical release grouping for diagnostics.

## Package layout

An `.spkg` package is a deterministic ZIP archive containing:

```text
plugin.json
module.manifest.json
<module assembly>.dll
optional module dependencies
optional assets/
```

`plugin.json` is consumed by StarPie's existing plugin scanner and loader.

`module.manifest.json` is consumed by the module installer and package-verification pipeline. It records the module version, assembly hash, SDK version, host compatibility range, Type Claims and capabilities.

## Runtime contract

The package installer extracts `.spkg` into the writable plugin host directory. StarPie then uses the existing scanner and runtime:

```text
.spkg
-> verify catalog hash
-> extract to plugin-data/<pluginId>/
-> PluginScanner
-> PluginManifestReader
-> PluginInstance
-> PluginLoadContext
-> PluginRuntime
```

The runtime does not load `.spkg` directly.

## 旧动作兼容

SDK 仍保留原有公开类型和启动服务，但不再生成或解释动作类型认领元数据。旧版启动权限回归可将 `LegacyPluginSourceRoot` 指向回迁前的 `src/` 目录运行；新宿主的权限和编辑器测试由 StarPie 主仓库维护。

## 进程模块（runtime = process，SDK 1.14）

模块的 plugin.json 里写 "runtime": "process"，它就由宿主**拉起一个独立进程**执行，宿主不加载任何程序集。

与程序集模块的差别：

| | 程序集模块 | 进程模块 |
|---|---|---|
| plugin.json 必填 | assembly / entryType / targetFramework | 都不需要；改为 command 与 actions |
| 动作来源 | 运行时 IActionContribution 自描述 | 清单 actions[] 静态声明 |
| 打包核心 | 入口程序集 | command[0] 指向的可执行文件 |
| 完整性 | assemblySha256 | files[]（逐文件 sha256 + size） |

### payload 不进仓库

可执行文件与 C# 的 DLL 同属构建产物：DLL 由 CI 用**本仓源码**编译，进程模块的 exe 来自**发布仓库的 Release 资产**。两者都不提交。

模块目录里放 payload.json 描述来源：

    { "repository": "Sunse666/Selinga", "releaseTag": "v0.5.0", "assetName": "selinga.exe",
      "sha256": "…", "extractTo": "bin/selinga.exe" }

build/Pack-Module.ps1 在打包前调用 build/Fetch-ModulePayload.ps1 取用它（支持 -PayloadPath 离线路径与 STARPIE_PAYLOAD_CACHE 缓存），任何哈希不符都会中止打包。

进程模块仍然需要一个 csproj（只复制 plugin.json、不编译代码）：整套构建/打包/目录链路以「工程 → bin/<配置>/<TFM> → .spkg」为骨架，没有工程就得给流程开第二条路。打包器会排除该工程自身产出的空壳程序集。

### 目录条目

- 每个 release 条目都带 runtime（assembly 或 process），缺省视为 assembly；
- 进程模块的 targetFramework 不是必填，目录条目里可以为 null；
- tests/catalog/Validate-CatalogV2.ps1 断言：进程模块条目必须是 runtime=process，程序集模块必须显式写 assembly。

### 工具链要求

目录生成与校验脚本使用 ConvertFrom-Json -Depth，**需要 PowerShell 7（pwsh）**。Windows PowerShell 5.1 会以「找不到参数 Depth」失败 —— CI 用 pwsh，本地手动跑这些脚本时同样要用 pwsh。
