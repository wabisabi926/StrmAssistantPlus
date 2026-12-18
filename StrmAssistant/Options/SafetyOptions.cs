using Emby.Web.GenericEdit;
using MediaBrowser.Model.Attributes;
using MediaBrowser.Model.LocalizationAttributes;
using StrmAssistant.Properties;
using System.ComponentModel;

namespace StrmAssistant.Options
{
    /// <summary>
    /// 体验增强 · 安全分组：演练模式只拦截破坏性操作；可重跑的元数据覆盖（如社区评分统一）不受影响。
    /// </summary>
    public class SafetyOptions : EditableOptionsBase
    {
        [DisplayNameL("ExperienceEnhanceOptions_Group_Safety", typeof(Resources))]
        public override string EditorTitle => Resources.ExperienceEnhanceOptions_Group_Safety;

        [DisplayNameL("ExperienceEnhanceOptions_DryRun_Dry_Run", typeof(Resources))]
        [DescriptionL("ExperienceEnhanceOptions_DryRun_Description", typeof(Resources))]
        [Required]
        public bool DryRun { get; set; } = false;
    }
}
