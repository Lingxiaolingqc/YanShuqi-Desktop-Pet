# 从源码构建 Windows 版

在 Windows 上打开 PowerShell，切换到仓库根目录。需要带有 WPF 和 C# 编译器的 .NET Framework 4.x。脚本使用系统编译器，构建时不需要下载 NuGet 包。

## 编译

```powershell
.\src\Build.ps1
```

输出文件是 `build\颜书齐桌宠.exe`。可以先执行下方的离屏自检。退出码为 0 表示所有内置画格都能读取和绘制。

```powershell
$check = Start-Process -FilePath '.\build\颜书齐桌宠.exe' -ArgumentList '--check' -WindowStyle Hidden -Wait -PassThru
$check.ExitCode
```

## 测试

先构建主程序，再构建测试程序。测试产生的临时设置和画面回读文件都放在 `build` 中。

```powershell
.\src\Build.ps1 -TestsOnly
Push-Location .\build
try {
    .\YanShuqi.WpfTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'WPF tests failed' }
} finally {
    Pop-Location
}
```

测试覆盖三套造型的 330 个画格、旧设置升级、六档大小、不同 DPI 下的点击区域、拖动和落地、视线和菜单。窗口使用隐藏模式，鼠标输入与多屏边界使用模拟值。部分断言在系统计时器回调中执行，检查总数会随运行时间略有变化。

## 资源与代码

| 位置 | 内容 |
| --- | --- |
| [Motion.cs](Motion.cs) | 动作时长、随机选择、视线与移动 |
| [Companion.cs](Companion.cs) 和 [Art.cs](Art.cs) | 按下与松开、拖动、点击区域和精灵图读取 |
| [PetWindow.cs](PetWindow.cs)、[Menu.cs](Menu.cs)、[Options.cs](Options.cs) | 窗口、菜单、托盘和本地偏好 |
| [Program.cs](Program.cs) 和 [app.manifest](app.manifest) | 程序入口、版本、自检和 DPI 设置 |
| [三套 v2 原图](../dot/) | 共享给 Windows 和 Dot 的九组动作、视线与静止格 |
| [assets](assets/) | 图标、三套分区点击、抬脚过渡和三套垂爪画面 |
| [Tests.cs](Tests.cs) | 独立测试入口 |

[构建脚本](Build.ps1)将八张 PNG 直接嵌入程序，运行时不需要把图片放在 EXE 旁边。v1 仅用于网页上传，不参与编译。


升级时程序会读取旧版的 relaxed 偏好。有效的 outfit 设置优先。首次启动默认 red，其余两个值为 relaxed 与 shihu。所有造型共用同一条动作时间线。
