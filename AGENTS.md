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
6. **自动填写 GitHub Release 信息**：
   - 每次修改版本号后，自动在当前仓库的 GitHub Release 页面填写 `Tag`（`v<a.b.c>`）、`Release title`（`Unknown Inventory Terminal v<a.b.c>`）与 `Release notes`（`docs/CHANGELOG.md` 中对应版本的更新记录正文），保留为待发布状态供用户手动检查并发布，不得代替用户点击创建或发布 Release。
   - 若因无 GitHub 账号、网络、权限或环境限制无法直接在页面预填，只准备并在回复中说明原因、完整列出上述 `Tag`、`Release title`、`Release notes` 三项待填内容，不声称已创建或发布 Release，供用户手动发布。
7. **修改版本号后的推送前准备与自动推送**：
   - 运行 `.\scripts\Build.ps1` 完成 Release 构建、单元测试与输入门测试（如需本地打包，可按需运行 `.\scripts\Package.ps1`）。
   - 检查 `git status` 与 `git diff`，确认没有无关改动或临时产物混入，完成规范的本地 `git commit`（如需发布标签，一并核对或创建对应的 `v<a.b.c>` 标签）。
   - 条件允许时优先自动推送到远端（如 `git push` 及对应标签）；若受网络、权限、环境限制或存在未确认的无关改动无法自动推送，则保留已就绪的本地提交，并在回复中明确说明推送前准备已完成及未推送的原因。
