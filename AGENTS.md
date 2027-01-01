# Unknown Inventory Terminal 协作规范

## 版本号与发布通道规范

本项目自 `1.0.0` 起采用 `x.y.z` 三段式语义版本号，并严格区分**开发版 Pre-release（带 `-dev` 后缀）**与**正式版 Latest Release（无 `-dev` 后缀）**：

1. **`x`（主版本号）**：只有用户明确要求时才可以修改，禁止自行变更。
2. **`y`（次版本号）**：用于大修改（新增功能、系统/交互大改等）；递增 `y` 时将 `z` 归零。
3. **`z`（修订号）**：用于小修改（修复 Bug、调整贴图、细节优化等）。
4. **仅文档修改 / 重复测试构建**：不修改版本号，不新建标签或触发 Release。
5. **日常开发版（Pre-release，带 `-dev` 后缀）**：
   - 在未收到用户明确“发布正式版”要求前，所有自动上传的 GitHub Release 都必须是 **Pre-release**（`prerelease=true`、`draft=false`、`make_latest=false`），版本号必须带 `-dev` 后缀（例如 `1.0.1-dev`、`1.1.0-dev`）。
   - 以上一个正式版（`Latest`）为基础确定开发版目标号：仅有小修改时首个开发版为 `x.y.(z+1)-dev`；包含大修改时首个开发版为 `x.(y+1).0-dev`。
   - 同一正式版周期内若继续产生后续开发版自动发布，在当前目标版本后依次递增为 `x.y.z-dev.2`、`x.y.z-dev.3`……；若本周期从小修改升级为大修改，则切换至 `x.(y+1).0-dev`。
6. **正式版（`Latest`，无 `-dev` 后缀，仅按用户明确要求发布）**：
   - **只有用户明确提出发布正式版要求后**，才允许发布无 `-dev` 后缀的正式版，并标记为 GitHub `Latest` Release（`prerelease=false`、`draft=false`、`make_latest=true`）。
   - 自上一个 `Latest` 以来累计的所有开发版修改必须**合并进同一个正式版本号**内：本周期仅含小修改则递增 `z`（如 `1.0.1`），包含大修改则递增 `y` 并将 `z` 归零（如 `1.1.0`），`x` 仅在用户明确要求时修改。
   - 发布正式版时，将本周期全部改动合并整理到 `docs/CHANGELOG.md` 对应的单一 `## x.y.z` 条目下。
7. **版本号同步范围**：
   - 统一版本源为 `src/Directory.Build.props` 中的 `<Version>`（Core 与插件程序集及加载日志均由其生成；BepInEx 5 `[BepInPlugin]` 元数据由构建目标自动剥离 `-dev` 后缀以保持 `System.Version` 兼容）。
   - 同步更新 `docs/CHANGELOG.md`（新增与 `<Version>` 完全一致的 `## <Version>` 记录）；如 README 中的版本标题需同步，一并更新。
8. **GitHub Actions 自动发布与防误发保护**：
   - **开发版自动预发布**：将 `<Version>` 更新为 `x.y.z-dev`（或 `x.y.z-dev.N`）并推送到 `master`，或推送 `v<x.y.z>-dev*` 标签（亦可在 Actions 页面通过 `workflow_dispatch` 手动补跑），由 `.github/workflows/release.yml` 在具备游戏依赖的 Windows 自助 Runner 上依次运行 `.\scripts\Build.ps1`、`.\scripts\Package.ps1` 与 `.\scripts\Publish-GitHubRelease.ps1`，直接创建或更新公开的 **Pre-release**。
   - **正式版显式发布**：仅将无 `-dev` 后缀的 `x.y.z` 推送到 `master` **不会**自动发布正式版；只有在用户明确要求发布正式版后，推送指向对应提交的 `v<x.y.z>` 正式标签，或在 Actions 页面运行 `workflow_dispatch` 并显式勾选 `publish_stable=true`，才会发布无 `-dev` 后缀的 `Latest` Release。
   - Release 元数据与附件由发布脚本统一校验：`Tag` 为 `v<Version>`，`Release title` 为 `Unknown Inventory Terminal v<Version>`，`Release notes` 取自 `docs/CHANGELOG.md` 中对应 `## <Version>` 正文，并上传 `dist/UnknownInventoryTerminal-<Version>.zip`。
   - 以远端 Actions 和公开 Release 页面为准确认发布结果。无法查询、工作流仍在排队或发布失败时，如实报告当前状态及补跑方式。
9. **版本发布前本地验证**：运行 `./scripts/Build.ps1`、`./tests/PublishGitHubRelease.Tests.ps1` 与 `./scripts/Package.ps1`，再用 `./scripts/Publish-GitHubRelease.ps1 -PrepareOnly` 离线核对 Release 元数据、通道标记（`prerelease` / `make_latest`）与发布包，并核对标签指向对应版本提交。

## 任务完成后的自动提交、推送与发布

**日常改动默认直接提交、推送并触发 `-dev` Pre-release，无需再次确认；正式版（`Latest`）必须等待用户明确要求。** 除非用户明确要求暂停或仅在本地处理，否则任务完成并通过适用检查后，按以下流程执行，不得以“仅本地交付”或“贴图再分发审计待确认”为由搁置推送；审计待核项应在交付报告中如实说明。

1. **提交**：任务改动完成并通过适用检查后，检查 `git status` 与 `git diff`，仅暂存任务相关文件，然后自动创建本地提交。文档任务同样适用。
2. **推送**：将全部待交付提交普通推送到 `origin/master`。
   - 常规功能或修复交付需更新为带 `-dev` 后缀的开发版本号，并一并推送指向该版本提交的 `v<x.y.z>-dev*` 标签。
   - **未收到用户明确“发布正式版”要求时，严禁创建或推送无 `-dev` 后缀的 `v<x.y.z>` 正式标签。**
   - 用 `git ls-remote` 核对远端分支和标签。遇到网络、权限、分支保护、标签冲突、分支分叉或混入来源不明的提交等实际阻碍时，保留本地提交并报告未推送的对象与具体原因，不得强推或改写历史。
3. **Release 核对**：
   - 日常开发版推送后，跟踪 GitHub Actions 工作流，核对生成的 Release 为公开的 **Pre-release**（`prerelease=true`、非草稿、未抢占 `Latest`）、标题及更新说明正确、ZIP 附件可下载且摘要与版本号匹配。
   - 仅当用户明确要求发布正式版时，将所有待合入修改归并至单一 `x.y.z` 版本并推送 `v<x.y.z>` 正式标签（或用 `workflow_dispatch` 且勾选 `publish_stable=true` 补跑），核对 Release 已公开且为 `Latest`（`prerelease=false`、无 `-dev` 后缀）且附件与摘要匹配。
   - 仅文档修改或重复构建且没有待发布版本时，只提交并推送，不另建版本标签或 Release。
