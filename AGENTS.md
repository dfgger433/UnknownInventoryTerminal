# Unknown Inventory Terminal 协作规范

## 版本号更新规范

本项目采用 `a.b.c` 三段式语义版本号，更新时必须遵循以下规则：

1. **`a`（主版本号）**：只可由用户明确要求更改，禁止自行变更。
2. **`b`（次版本号）**：只可以在新添加功能或功能大改后更改（更新 `b` 时将 `c` 归零）。
3. **`c`（修订号）**：用于修改贴图、修复 Bug 或功能小改。
4. **仅文档修改 / 重复测试构建**：不修改版本号。
5. **版本号同步范围**：
   - 统一版本源为 `src/Directory.Build.props` 中的 `<Version>`（插件与 Core 程序集及加载日志均由其生成）。
   - 同步更新 `docs/CHANGELOG.md`（新增对应版本记录）；如 `README.md` 中的版本标题需同步，一并更新。
6. **GitHub Actions 自动公开发布 Release**：
   - 推送版本变更到 `master` 或推送 `v<a.b.c>` 标签后（亦可在 Actions 页面通过 `workflow_dispatch` 手动触发或对已有版本补跑），由 `.github/workflows/release.yml` 在具备游戏依赖的 Windows 自助 Runner 上自动运行 `.\scripts\Build.ps1` 与 `.\scripts\Package.ps1`，再通过 `.\scripts\Publish-GitHubRelease.ps1` 直接创建或更新公开的 GitHub Release。
   - Release 元数据与附件由发布脚本统一生成并校验：`Tag` 为 `v<a.b.c>`，`Release title` 为 `Unknown Inventory Terminal v<a.b.c>`，`Release notes` 取自 `docs/CHANGELOG.md` 中对应版本的更新记录正文，并上传 `dist/UnknownInventoryTerminal-<a.b.c>.zip`。
   - 以远端 Actions 和公开 Release 页面为准确认发布结果。无法查询、工作流仍在排队或发布失败时，如实报告当前状态及补跑方式。
7. **版本发布前验证**：运行 `./scripts/Build.ps1` 完成 Release 构建、单元测试与输入门测试，再运行 `./scripts/Package.ps1` 生成发布包。可用 `./scripts/Publish-GitHubRelease.ps1 -PrepareOnly` 离线核对 Release 元数据与发布包。核对 `v<a.b.c>` 标签指向对应的版本提交。

## 任务完成后的自动提交、推送与发布

**默认直接提交并推送，无需用户确认。** 除非用户明确要求暂停或仅在本地处理，否则任务完成并通过适用检查后，必须执行以下流程，不得再询问是否推送或发布。不得以“仅本地交付”或“贴图再分发审计待确认”为由搁置推送；审计待核项应在交付报告中如实说明。

1. **提交**：任务改动完成并通过适用检查后，检查 `git status` 与 `git diff`，仅暂存任务相关文件，然后自动创建本地提交。文档任务同样适用。
2. **推送**：将全部待交付提交普通推送到 `origin/master`，有待发布版本时一并推送指向版本提交的 `v<a.b.c>` 标签。用 `git ls-remote` 核对远端分支和标签。遇到网络、权限、分支保护、标签冲突或混入来源不明的提交等实际阻碍时，保留本地提交并报告未推送的对象与具体原因，不得强推或改写历史。
3. **公开发布**：由 GitHub Actions 自动创建或更新公开 Release。跟踪分支和标签触发的工作流，核对 Release 已公开且非草稿、标题及更新说明正确、ZIP 附件可下载且摘要和版本匹配。若标签已在远端但发布未完成，可通过 `workflow_dispatch` 选择该标签补跑。仅文档修改或重复构建且没有待发布版本时，只提交并推送，不另建版本标签或 Release。
