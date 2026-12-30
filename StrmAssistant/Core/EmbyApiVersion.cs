using System;

namespace StrmAssistant.Core
{
    /// <summary>
    /// Emby API版本枚举，用于标识 4.10 / 4.11 的 API 行为。
    /// 仅支持 Emby 4.10 / 4.11，4.9 及更早版本不再兼容。
    ///
    /// 数值编码规则（保证与 <see cref="Version"/> 同序）：
    ///     major * 1_000_000 + minor * 100_000 + build * 1_000 + revision
    /// 例：4.10.0.0 = 5_000_000；4.11.0.0 = 5_100_000。
    /// </summary>
    public enum EmbyApiVersion
    {
        /// <summary>
        /// 未知版本（低于 4.10 或未识别）
        /// </summary>
        Unknown = 0,

        /// <summary>
        /// 4.10.x 版本分档。
        /// </summary>
        V4_10 = 5000000,

        /// <summary>
        /// 4.11.x 版本（实现层重度混淆；契约层不变）
        /// </summary>
        V4_11 = 5100000
    }
}
