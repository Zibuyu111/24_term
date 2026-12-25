using UnityEngine;

namespace Exp01.Util
{
    /// <summary>
    /// 运行时生成径向光晕贴图与加法混合材质，避免外部图片资源依赖。
    /// 静态缓存（同一域内复用），粒子与种子共用。
    /// </summary>
    public static class GlowAssets
    {
        private static Texture2D _glow;
        private static Material _additive;

        public static Texture2D Glow()
        {
            if (_glow != null) return _glow;

            const int size = 64;
            var pixels = new Color[size * size];
            var center = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = x - center;
                var dy = y - center;
                var r = Mathf.Sqrt(dx * dx + dy * dy) / center;
                var a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.6f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }

            _glow = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Exp01_Glow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _glow.SetPixels(pixels);
            _glow.Apply();
            return _glow;
        }

        public static Material AdditiveMaterial()
        {
            if (_additive != null) return _additive;

            var shader = Shader.Find("Exp01/AdditiveGlow");
            if (shader == null)
            {
                Debug.LogWarning("[GlowAssets] 找不到 Exp01/AdditiveGlow（应位于 Assets/Shaders/），回退 Sprites/Default，辉光效果会打折。");
                shader = Shader.Find("Sprites/Default");
                if (shader == null) return null;
            }

            _additive = new Material(shader) { mainTexture = Glow() };
            if (_additive.HasProperty("_Intensity")) _additive.SetFloat("_Intensity", 1.6f);
            return _additive;
        }
    }
}
