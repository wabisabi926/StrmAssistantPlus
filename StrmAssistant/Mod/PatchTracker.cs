using StrmAssistant.Common;
using StrmAssistant.Core;
using System;
using System.Collections.Generic;

namespace StrmAssistant.Mod
{
    public enum PatchApproach
    {
        None,
        Reflection,
        Harmony
    }
    
    public enum PatchStatus
    {
        /// <summary>
        /// 未初始化
        /// </summary>
        NotInitialized,
        
        /// <summary>
        /// 初始化中
        /// </summary>
        Initializing,
        
        /// <summary>
        /// 初始化成功
        /// </summary>
        Initialized,
        
        /// <summary>
        /// 已应用
        /// </summary>
        Applied,
        AlternativeActive,
        
        /// <summary>
        /// 初始化失败
        /// </summary>
        Failed,
        
        /// <summary>
        /// 不支持
        /// </summary>
        NotSupported
    }

    public class PatchTracker
    {
        public PatchTracker(Type patchType, PatchApproach defaultApproach)
        {
            PatchType = patchType;
            DefaultPatchApproach = defaultApproach;
            FallbackPatchApproach = defaultApproach;
            Status = PatchStatus.NotInitialized;
            InitializedAt = null;
            ErrorMessages = new List<string>();

            PatchManager.PatchTrackerList.Add(this);
        }

        public Type PatchType { get; set; }

        public PatchApproach DefaultPatchApproach { get; }

        public PatchApproach FallbackPatchApproach { get; set; }

        public bool IsSupported { get; set; } = true;

        /// <summary>
        /// 用户是否启用了该功能。未启用的模块不参与健康检查，也不应显示为失败。
        /// </summary>
        public bool IsFeatureEnabled { get; set; } = true;

        /// <summary>
        /// 当前 Emby 版本上由原生能力替代、设计上不适用（不是目标缺失或故障）。
        /// 健康汇总时归入 Skipped，不计入 Unsupported / Failed。
        /// </summary>
        public bool IsNotApplicable { get; set; }

        /// <summary>
        /// 未解析到的目标（assembly/type/method/signature）。为空表示目标已全部就绪。
        /// </summary>
        public List<string> MissingTargets { get; } = new List<string>();
        
        /// <summary>
        /// 补丁状态
        /// </summary>
        public PatchStatus Status { get; set; }
        
        /// <summary>
        /// 初始化时间
        /// </summary>
        public DateTime? InitializedAt { get; set; }
        
        /// <summary>
        /// 错误消息列表
        /// </summary>
        public List<string> ErrorMessages { get; }
        public string AlternativeReason { get; set; }
        
        /// <summary>
        /// 是否为核心补丁（失败时会影响整体功能）
        /// </summary>
        public bool IsCoreFeature { get; set; } = true;
        
        /// <summary>
        /// 功能描述
        /// </summary>
        public string Description { get; set; }
        
        /// <summary>
        /// 添加错误消息
        /// </summary>
        public void AddError(string message)
        {
            if (!string.IsNullOrEmpty(message))
            {
                ErrorMessages.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
            }
        }
        
        /// <summary>
        /// 清空错误消息
        /// </summary>
        public void ClearErrors()
        {
            ErrorMessages.Clear();
        }
        
        /// <summary>
        /// 是否有错误
        /// </summary>
        public bool HasErrors => ErrorMessages.Count > 0;
        
        /// <summary>
        /// 是否成功运行（使用Harmony或Reflection）
        /// </summary>
        public bool IsRunning => FallbackPatchApproach != PatchApproach.None;

        /// <summary>
        /// 补丁是否真实健康。已应用的重载可能失败并回退 Reflection，不能仅凭 IsRunning 判定成功。
        /// </summary>
        public bool IsHealthy =>
            IsSupported &&
            FallbackPatchApproach != PatchApproach.None &&
            MissingTargets.Count == 0 &&
            !HasErrors &&
            (Status == PatchStatus.Initialized || Status == PatchStatus.Applied ||
             Status == PatchStatus.AlternativeActive);

        public void MarkInitialized()
        {
            Status = PatchStatus.Initialized;
            InitializedAt = DateTime.Now;
        }

        public void MarkUnsupported()
        {
            IsSupported = false;
            FallbackPatchApproach = PatchApproach.None;
            Status = PatchStatus.NotSupported;
        }

        /// <summary>
        /// 标记为当前 Emby 版本上不适用（由原生能力替代）。与 <see cref="MarkUnsupported"/>
        /// 的区别：不适用不是缺失或故障，健康汇总归入 Skipped，不计 Unsupported。
        /// </summary>
        public void MarkNotApplicable(string reason)
        {
            IsNotApplicable = true;
            IsSupported = false;
            FallbackPatchApproach = PatchApproach.None;
            Status = PatchStatus.NotSupported;
            if (!string.IsNullOrWhiteSpace(reason)) AlternativeReason = reason;
        }

        public void MarkFailed(string message)
        {
            if (!string.IsNullOrWhiteSpace(message)) AddError(message);
            FallbackPatchApproach = PatchApproach.None;
            Status = PatchStatus.Failed;
        }

        public void MarkComponentsUnavailable(string message, EmbyApiVersion version)
        {
            if (ApiAvailabilityPolicy.MissingComponentsAreUnsupported(version))
            {
                MarkUnsupported();
            }
            else
            {
                MarkFailed(message);
            }
        }

        public void MarkInitializationFailed(string message)
        {
            if (!string.IsNullOrWhiteSpace(message)) AddError(message);
            FallbackPatchApproach = PatchApproach.None;
            Status = PatchStatus.Failed;
        }

        public void MarkAlternativeActive(string reason)
        {
            AlternativeReason = reason;
            Status = PatchStatus.AlternativeActive;
        }

        public void CompletePatch()
        {
            if (Status == PatchStatus.AlternativeActive && !HasErrors) return;
            Status = HasErrors ? PatchStatus.Failed : PatchStatus.Applied;
        }
        
        /// <summary>
        /// 获取状态摘要
        /// </summary>
        public string GetStatusSummary()
        {
            var approach = FallbackPatchApproach == DefaultPatchApproach 
                ? $"{FallbackPatchApproach}" 
                : $"{DefaultPatchApproach} → {FallbackPatchApproach}";
                
            return $"{PatchType.Name}: {Status} ({approach})";
        }
    }
}
