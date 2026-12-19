# 用数字汇总生成晚报

应用约每 30 秒在本机更新一次当天的 JSON。想试用 AI 复盘时，可以先在 PowerShell 中查看当日汇总，确认愿意分享后再手动复制给自己选用的 AI 服务。

```powershell
$day = Get-Date -Format 'yyyy-MM-dd'
Get-Content -Raw -LiteralPath "$env:LOCALAPPDATA\ScreenTimeLocal\summary-$day.json"
```

文件不含应用名和逐条记录，但时间、使用习惯等仍属于个人信息。发送给在线服务后，数据由对应服务处理。无需分享整个目录或 CSV。

## 提示词示例

> 只根据这份汇总写一段简短中文晚报。标明实际记录范围，列出学习软件、娱乐和游戏时长，以及最长连续学习软件时长。说明从学习切向娱乐的次数和总时间。把秒数换算成分钟。不要把娱乐称为浪费，也不要把软件时长当成真实学习时长。最后给出一条明天可以尝试的具体建议。数据不足时直接说明。

若使用支持本机文件读取的定时助手，可将以上提示词设成每天 23:30 的任务，限定只读取当天的数字汇总。请先检查该助手的文件权限和隐私设置。Windows 通知与外部任务独立。

## 字段

| 名称 | 含义 |
| --- | --- |
| date | 本地日期 YYYYMMDD |
| generated / first / last | 生成时间、首条及末条记录的时刻，HHmm 数值，如 805 表示 08:05 |
| active / idle | 前台与空闲秒数 |
| study / entertainment / game / other | 各类前台秒数 |
| longestStudy | 最长连续学习类软件秒数 |
| switches / afterSwitch | 排除计划休息后的切换次数、对应娱乐和游戏秒数 |
| returns / meanReturn | 已确认返回次数及平均离开秒数，无完整记录时均为 0 |
| planned | 排除的计划休息次数 |
| peakHour / peakLeisure | 娱乐与游戏最多的整点小时和该小时的娱乐游戏秒数 |
| limit | 每日娱乐游戏上限秒数，0 表示未设置 |
| priorDays / priorStudy / priorLeisure | 前 14 天有前台记录的天数、学习总秒数、娱乐游戏总秒数 |
| priorHour / priorHits / priorTrials | 所选日之前 14 天选出的钟点、该钟点学习后转娱乐次数和可判断的学习结束次数。两项计数均排除计划休息，未转娱乐的有效样本仍计入 priorTrials |

小时值为 -1 时没有可用结论。首末记录之间可能有暂停、睡眠等未采集的时段。
