# Code signing policy

## Windows 发布者

[GitHub Releases 上的 0.6.6](https://github.com/wp-i/zhihuo/releases/tag/v0.6.6) 没有 Windows Authenticode 签名。主分支的开发构建只用于测试。请留意 Windows 的来源和信誉提示。遇到来源不明、校验失败或系统拦截时请停止安装。

[GitHub 构建来源证明](https://github.com/wp-i/zhihuo/attestations/82720478)可核对这份安装包来自哪个仓库、工作流和提交。SHA-256 可用于核对下载内容。两者都不能为 Windows 验证发布者。

## 审核与发布

- [wp-i](https://github.com/wp-i) 负责维护代码、审核外部改动和批准正式发布。项目尚未启用第三方代码签名服务。
- 构建从公开源码开始。打包时检查主程序、安装助手及安装包的产品名和文件版本，在隔离账户安装后检查卸载程序。依赖及许可见[第三方声明](../vendor/NOTICES.txt)。
- 下一版正式发布前，维护者需核对最终文件的发布者、可信签名、时间戳和版本，并针对这些文件重新验证安装、首次使用、重装和卸载。校验值和构建证明应与实际提供下载的文件一致。

## 隐私

离线安装版无需登录，不收集使用统计，不上传代码、练习进度或作品。编辑器、JavaScript 引擎及示例画面均在本机运行。用户主动打开外部链接时，浏览器会访问相应网站。

默认存档位置为 `%LOCALAPPDATA%\Zhihuo\Workshop`。卸载保留存档。若要清除，请先退出枝火，按需备份该目录，确认没有其他版本使用它后再自行处理。
