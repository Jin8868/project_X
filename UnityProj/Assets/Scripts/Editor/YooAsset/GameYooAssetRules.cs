using System;
using System.IO;
using UnityEditor;
using YooAsset.Editor;

namespace Game.Editor
{
    /// <summary>
    /// 按 Assets/Res 根目录生成无扩展名的相对资源地址。
    /// </summary>
    [DisplayName("定位地址: Res相对路径")]
    public sealed class AddressByResPath : IAddressRule
    {
        private const string RESROOT = "Assets/Res/"; // 业务资源统一收集根目录。

        /// <summary>
        /// 计算资源在包内的逻辑定位地址。
        /// </summary>
        /// <param name="data">YooAsset 地址规则上下文。</param>
        /// <returns>去掉根目录前缀与扩展名后的逻辑地址。</returns>
        /// <exception cref="InvalidOperationException">资源路径不在 Assets/Res/ 目录下。</exception>
        public string GetAssetAddress(AddressRuleData data)
        {
            if (!data.AssetPath.StartsWith(RESROOT, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"资源不在 {RESROOT} 目录下：{data.AssetPath}");
            }

            string relativePath = data.AssetPath.Substring(RESROOT.Length);
            return Path.ChangeExtension(relativePath, null).Replace('\\', '/');
        }
    }

    /// <summary>
    /// 收集非 Build Settings 启用列表中的热更新场景。
    /// </summary>
    [DisplayName("收集场景: 排除Build Settings场景")]
    public sealed class CollectHotUpdateScene : IFilterRule
    {
        /// <summary>当前过滤规则检索的资源类型。</summary>
        public string FindAssetType => EAssetSearchType.Scene.ToString();

        /// <summary>
        /// 判断指定资源是否作为业务场景收集到资源包。
        /// </summary>
        /// <param name="data">YooAsset 过滤规则上下文。</param>
        /// <returns>属于未加入主包场景列表的场景资源时返回 true。</returns>
        public bool IsCollectAsset(FilterRuleData data)
        {
            string extension = Path.GetExtension(data.AssetPath);
            if (!string.Equals(extension, ".unity", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".scene", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // 排除已在 Build Settings 中启用的主包启动场景。
            string assetPath = data.AssetPath.Replace('\\', '/');
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled &&
                    string.Equals(scene.path.Replace('\\', '/'), assetPath, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// 仅收集 SpriteAtlas 图集资产，避免将同目录下的散图源纹理重复打入资源包。
    /// </summary>
    [DisplayName("收集图集: 仅SpriteAtlas")]
    public sealed class CollectSpriteAtlas : IFilterRule
    {
        /// <summary>当前过滤规则检索的资源类型。</summary>
        public string FindAssetType => EAssetSearchType.All.ToString();

        /// <summary>
        /// 判断指定资源是否为 SpriteAtlas 图集文件。
        /// </summary>
        /// <param name="data">YooAsset 过滤规则上下文。</param>
        /// <returns>扩展名为 .spriteatlas 或 .spriteatlasv2 时返回 true。</returns>
        public bool IsCollectAsset(FilterRuleData data)
        {
            string extension = Path.GetExtension(data.AssetPath);
            return string.Equals(extension, ".spriteatlasv2", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, ".spriteatlas", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// 仅收集 Spine 骨骼入口资产（*_SkeletonData.asset）及 Unity 动画入口资产，避免 Spine 同名 .json 与 .png 去扩展名后地址冲突。
    /// </summary>
    [DisplayName("收集动画: Spine骨骼与动画入口")]
    public sealed class CollectAnimationEntry : IFilterRule
    {
        /// <summary>当前过滤规则检索的资源类型。</summary>
        public string FindAssetType => EAssetSearchType.All.ToString();

        /// <summary>
        /// 判断指定资源是否为可独立加载的动画入口资产；其余依赖纹理、材质与文本由 Unity 自动随主资产打包。
        /// </summary>
        /// <param name="data">YooAsset 过滤规则上下文。</param>
        /// <returns>属于 Spine SkeletonData 或 Unity 动画/控制器/Timeline 资产时返回 true。</returns>
        public bool IsCollectAsset(FilterRuleData data)
        {
            string assetPath = data.AssetPath;
            if (assetPath.EndsWith("_SkeletonData.asset", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string extension = Path.GetExtension(assetPath);
            return string.Equals(extension, ".anim", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, ".controller", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, ".overrideController", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, ".playable", StringComparison.OrdinalIgnoreCase);
        }
    }
}
