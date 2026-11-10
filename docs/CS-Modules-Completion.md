# Chengcheng Sprint 1 模块完成记录

本记录是当前实现说明；此前 CS-Sprint1.md 中“Update 只保留手动值”等描述属于历史版本。

## 三个模块

- Actuator：继承当前 Device，实现 IActuator。初始停止，重复 Start/Stop 不重复执行；
  OnStart/OnStop 成功后才更新状态，异常时保持上次成功状态。抽象钩子由未来的
  Compressor/Fan 实现。本轮审查确认已有行为，无需修改文件。
- TempSensor：继承当前 Sensor，实现 ISensor。支持手动读写、有限数值校验及
  -20/-16/-14°C；没有报警分类或自行设定温度阈值。
- HumiditySensor：继承当前 Sensor，实现 ISensor。支持手动读写，接受含端点的
  0–100% RH（包括 65/85）；拒绝越界、NaN、正负无穷。

两个传感器数值变化后同步触发 ReadingChanged，相同数值不通知。事件中可以读取
sender 的 CurrentValue；订阅方抛出异常时异常向调用方传播，已更新的读数不会回滚。
这些类用于顺序调用；没有新增并发或硬件控制承诺。

## 循环模拟

原有 `(id, name, initialValue)` 构造函数保持手动模式：Update 不改变读数。
新增 `(id, name, IEnumerable<double> readings)` 支持有限、非空序列。
构造时复制并校验所有数据；首项为初值，每次 Update 前进一步，末项后回到首项。
单值及重复值不会产生重复通知。SetReading 可临时覆盖读数，但不重置播放位置。

LoopingReadings 是两个传感器共享的内部辅助类，避免重复维护循环逻辑。
调用方负责文件格式解析或数据库查询，传感器只接收数值，因此不需要数据库依赖。
例如每行一个温度值的文本文件：

```csharp
var readings = System.IO.File.ReadLines(path)
    .Select(line => double.Parse(line, System.Globalization.CultureInfo.InvariantCulture));
var sensor = new ColdStorage.Sensors.TempSensor("t1", "Freezer", readings);
sensor.ReadingChanged += (_, _) => Console.WriteLine(sensor.CurrentValue);
sensor.Update(); // 前进一项；由调用方决定轮询频率
```

示例需要 `using System; using System.Linq;`。数据库查询结果也可作为 readings 传入。
必须提供有限序列；本设计不持续轮询数据库或重新加载文件。文件 I/O、解析和查询异常
由调用方处理，不会被吞掉。

## Message Bus 边界

没有更改总线，也没有定义新的遥测事件协议。目前保留 ReadingChanged。
负责集成的队友需要在事件处理程序中读取 Id、CurrentValue、Unit，再按团队确认的
事件名和载荷调用现有总线 Publish。当前没有传感器总线发布实现或发布测试。

## 实际验证

在仓库根目录执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Run-Isolated.ps1
dotnet build ColdStorage.csproj
dotnet test tests/ColdStorage.Tests/ColdStorage.Tests.csproj
```

隔离测试：30 通过，0 失败，0 跳过。使用真实模块源码和真实 Framework 接口；
仅 Device、Sensor 使用仓库外临时工程中的空测试桩，不验证真实基类行为。
覆盖身份、接口、启停和失败状态、温湿度数值及边界、事件及去重、文件数据播放、
循环、单值序列、数据快照、非法序列和手动覆盖。原 Zone 测试改为直接测试模块接口，
避免本套模块测试依赖无关 Zone 实现。

隔离脚本保留临时工程和 TestResults/isolated.trx，并打印路径以供检查。
真实项目 build/test 均因现有 Device.cs、Sensor.cs 的 10 个语法错误失败；
真实项目测试没有运行，不能宣称全项目编译或集成通过。

本轮没有修改队友文件或共享项目配置。三个模块自身要求已实现并经隔离验证；
可以作为独立工作提交审查，但真实基类及总线集成仍需之后验证。
当前分支：feature/chengcheng_Sensors_Actuator_implementation。未自动 commit/push/merge。
