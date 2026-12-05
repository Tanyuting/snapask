# SnapAsk

**截图现场，整理问题，更快问 AI。**

SnapAsk 是一个 Windows 桌面截图助手，面向“某个问题难以复制，只能截图说明”的场景。选好工作模式，连续截取问题相关画面，整理顺序后，一键复制带有提示词和截图的长图，粘贴到 Gemini 等 AI 对话。

## 功能

- 全局快捷键 `Ctrl+Shift+S`：在任意应用中开始区域截图。
- 多张连续截图：缩略图编号，可调整顺序或删除单张。
- 场景提示词：通用提问、报错排查、操作流程复盘、界面检查、代码审查、代码解释、翻译和总结比较。
- 一键复制：把提示词放在拼图顶部，截图按编号顺序拼接，粘贴到 Gemini 一次提交。
- 提示词要求信息不清楚时先询问，避免根据模糊截图猜测。
- 本地处理截图，不需要账号、API 密钥或上传服务。

## 运行

要求：Windows 10 或更新版本、.NET 10 SDK。

```powershell
dotnet run --project .\src\SnapAsk\SnapAsk.csproj
```

全局快捷键若被其他软件占用，SnapAsk 会提示使用窗口中的截图按钮。

## 发布 Windows 版本

```powershell
dotnet publish .\src\SnapAsk\SnapAsk.csproj -c Release -r win-x64 --self-contained true
```

输出位于 `src/SnapAsk/bin/Release/net10.0-windows/win-x64/publish/`。GitHub Actions 也会在推送 `v*` 标签时自动构建并上传 Windows x64 发布包。

## GitHub 上传

在此文件夹中初始化并推送：

```powershell
git init
git add .
git commit -m "Initial SnapAsk release"
git branch -M main
git remote add origin https://github.com/<你的用户名>/SnapAsk.git
git push -u origin main
```

## 路线图

- [ ] 截图重点圈选、箭头和敏感信息模糊
- [ ] 自定义提示词模板
- [ ] 追问闭环和常用 AI 入口
- [ ] 安装包与自动更新

## 贡献

欢迎通过 GitHub Issues 报告问题或提交 Pull Request。反馈问题时请附 Windows 版本、复现步骤和必要截图。默认保持截图本地处理，不添加未经明确同意的遥测。

## 许可证

MIT，详见 [LICENSE](LICENSE)。
