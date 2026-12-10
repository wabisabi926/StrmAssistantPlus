using System;
using System.Collections.Generic;
using System.Reflection;
using MediaBrowser.Controller.Entities;
using StrmAssistant.Core;

namespace StrmAssistant.Common
{
    /// <summary>
    /// 解析所有「声明了 <see cref="BaseItem.GetDeletePaths"/>」的类型。
    ///
    /// 该方法在 BaseItem 上是 virtual，MediaBrowser.Controller 里还有 MusicAlbum / MusicArtist
    /// 两个重写实现。Emby 的删除流程用 callvirt 调用，只补 BaseItem 会漏掉重写类型，
    /// 所以必须把每个声明处都补上。
    /// </summary>
    public static class DeletePathTargetResolver
    {
        private const BindingFlags DeclaredInstance =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        public static List<MethodInfo> ResolveAll()
        {
            var targets = new List<MethodInfo>();
            var parameterTypes = new[] { typeof(bool), typeof(BaseItem[]) };

            foreach (var type in EmbyTargetResolver.GetLoadableTypes(typeof(BaseItem).Assembly))
            {
                if (type == null) continue;

                try
                {
                    var method = type.GetMethod(nameof(BaseItem.GetDeletePaths), DeclaredInstance, null,
                        parameterTypes, null);
                    if (method != null) targets.Add(method);
                }
                catch
                {
                    // 个别类型基类无法加载时跳过
                }
            }

            return targets;
        }
    }
}
