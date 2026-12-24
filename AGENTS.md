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
   - 推送版本变更到 `master` 或推送 `v<a.b.c>` 标签后（亦可在 Actions 页面通过 `workflow_dispatch` 手动触发或对已有版本补跑），由 `.github/workflows/release.yml` 在具备游戏依赖的 Windows 自助 Runner 上自动运行 `.\scripts\Build.ps1` 与 `.\scripts\Package.ps1`，再通过 `.\scripts\Publish-GitHubRelease.ps1` 直接创建或更新公开的 GitHub Release（`draft=false`，无需预填草稿或人工点击发布）。
   - Release 元数据与附件由发布脚本统一生成并校验：`Tag` 为 `v<a.b.c>`，`Release title` 为 `Unknown Inventory Terminal v<a.b.c>`，`Release notes` 取自 `docs/CHANGELOG.md` 中对应版本的更新记录正文，并上传 `dist/UnknownInventoryTerminal-<a.b.c>.zip`。
   - 本机无 GitHub 凭据、未推送至远端或 Runner 尚未就绪时，不得声称 GitHub Actions 已运行或 Release 已发布；应在回复中如实说明远端验证或补跑方式。
7. **修改版本号后的推送前准备与自动推送**：
   - 运行 `.\scripts\Build.ps1` 完成 Release 构建、单元测试与输入门测试，并运行 `.\scripts\Package.ps1`（可配合 `.\scripts\Publish-GitHubRelease.ps1 -PrepareOnly` 离线核对 Release 元数据与发布包）。
   - 检查 `git status` 与 `git diff`，确认没有无关改动或临时产物混入，完成规范的本地 `git commit`（如需发布标签，一并核对或创建对应的 `v<a.b.c>` 标签）。
   - 条件允许时优先自动推送到远端（如 `git push` 及对应标签，触发 GitHub Actions 自动创建并公开 Release）；若受网络、权限、环境限制或存在未确认的无关改动无法自动推送，则保留已就绪的本地提交，并在回复中明确说明推送前准备已完成及未推送的原因。
