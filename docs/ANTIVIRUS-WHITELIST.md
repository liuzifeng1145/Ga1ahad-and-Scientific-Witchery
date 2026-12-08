# 杀毒软件误报 / 白名单说明

GASW 的 Windows 安装器和 Agent 没有代码签名，部分杀毒软件（尤其是 360）可能误报，这是已知问题。

## 360 添加白名单

打开 360：

1. 设置 / 安全防护中心
2. 信任区 / 白名单
3. 添加目录：

```text
%LOCALAPPDATA%\Programs\GASW
```

4. 再把这几个文件加入信任：

```text
GASW-Setup-0.3.exe
GASW-Setup-0.3.1.exe
GASW.Agent.exe
```

建议先核对 SHA-256：

```text
0.3 EXE    AF513335D44C9C9C4411770C00CF5899A904352B92AAF34262468FF0277DF87D
0.3.1 EXE  FCC8838AC1EDDA02FB4B92CC315BFC843A922D2448B00E8DD2FB86E80CDEFF60
```

## Windows Defender

如果使用 Defender，也需要把安装目录加入排除项。需要管理员权限，命令示例：

```powershell
Add-MpPreference -ExclusionPath "$env:LOCALAPPDATA\Programs\GASW"
```

## 正式下载地址

- https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/latest/GASW-Setup.exe
- https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/latest/GASW-android.apk

0.3.1 不上官网，只在 Gitee Release：
`releases/tag/v0.3.1`
