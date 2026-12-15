using System;
using UnityEngine;

namespace DigitalTwin.VillaCamera
{
    /// <summary>
    /// Điều khiển Tivi thông minh trong biệt thự (Phòng khách Tầng 1 & Phòng giải trí Tầng 3):
    /// - Tạo màn hình hiển thị Smart TV sắc nét (hình nền phong cảnh hoàng hôn + thanh giao diện Smart Home) khi BẬT.
    /// - Đèn nguồn LED dưới viền TV đổi màu (Đỏ chờ = TẮT, Xanh ngọc = BẬT) + ánh sáng hắt nhẹ từ màn hình khi BẬT.
    /// </summary>
    public class SmartTVController : MonoBehaviour
    {
        [Header("TV Metadata")]
        [SerializeField] private string tvDisplayName = "Tivi Phòng khách";
        [SerializeField] private int screenThemeSeed = 0;

        [Header("Visual References")]
        [SerializeField] private MeshRenderer screenSurfaceRenderer;
        [SerializeField] private MeshRenderer powerLedRenderer;
        [SerializeField] private Light screenAmbientLight;

        public event Action<bool> OnPowerChanged;

        public string TVDisplayName => tvDisplayName;
        public bool IsOn => _isOn;
        public Vector3 ScreenCenterWorldPos => screenSurfaceRenderer != null
            ? screenSurfaceRenderer.bounds.center
            : transform.position;

        private bool _isOn;
        private float _brightness;
        private Material _screenRuntimeMat;
        private Material _ledRuntimeMat;
        private Texture2D _proceduralScreenTex;

        private static readonly Color LedStandbyColor = new Color(0.92f, 0.22f, 0.18f, 1f);
        private static readonly Color LedActiveColor = new Color(0.10f, 0.90f, 0.48f, 1f);

        private void Awake()
        {
            PrepareRuntimeResources();
            ApplyVisualImmediate();
        }

        private void Update()
        {
            float target = _isOn ? 1f : 0f;
            if (!Mathf.Approximately(_brightness, target))
            {
                _brightness = Mathf.MoveTowards(_brightness, target, 2.8f * Time.deltaTime);
                ApplyBrightness(_brightness);
            }
            else if (_isOn && _screenRuntimeMat != null)
            {
                // Nhịp sáng màn hình TV chuyển động nhẹ chân thực như đang phát phim
                float pulse = 1.0f + Mathf.Sin(Time.time * 1.4f + screenThemeSeed) * 0.06f;
                ApplyBrightness(pulse);
            }
        }

        private void OnDestroy()
        {
            if (_screenRuntimeMat != null) Destroy(_screenRuntimeMat);
            if (_ledRuntimeMat != null) Destroy(_ledRuntimeMat);
            if (_proceduralScreenTex != null) Destroy(_proceduralScreenTex);
        }

        public void WireTV(
            string displayName,
            int themeSeed,
            MeshRenderer screenRenderer,
            MeshRenderer ledRenderer,
            Light ambientLight)
        {
            tvDisplayName = displayName;
            screenThemeSeed = themeSeed;
            screenSurfaceRenderer = screenRenderer;
            powerLedRenderer = ledRenderer;
            screenAmbientLight = ambientLight;
        }

        public void SetPower(bool on)
        {
            if (_isOn == on) return;
            _isOn = on;
            UpdatePowerLed();
            OnPowerChanged?.Invoke(_isOn);
        }

        public void TogglePower() => SetPower(!_isOn);

        private void PrepareRuntimeResources()
        {
            if (!Application.isPlaying) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (_proceduralScreenTex == null)
            {
                _proceduralScreenTex = GenerateSmartTVTexture(screenThemeSeed);
            }

            if (screenSurfaceRenderer != null && _screenRuntimeMat == null)
            {
                _screenRuntimeMat = new Material(lit) { name = "Mat_SmartTV_ScreenRT" };
                _screenRuntimeMat.SetTexture("_BaseMap", _proceduralScreenTex);
                _screenRuntimeMat.SetTexture("_EmissionMap", _proceduralScreenTex);
                _screenRuntimeMat.SetFloat("_Metallic", 0.05f);
                _screenRuntimeMat.SetFloat("_Smoothness", 0.92f);
                screenSurfaceRenderer.sharedMaterial = _screenRuntimeMat;
            }

            if (powerLedRenderer != null && _ledRuntimeMat == null)
            {
                _ledRuntimeMat = new Material(lit) { name = "Mat_SmartTV_LedRT" };
                powerLedRenderer.sharedMaterial = _ledRuntimeMat;
            }
        }

        private void ApplyVisualImmediate()
        {
            _brightness = _isOn ? 1f : 0f;
            ApplyBrightness(_brightness);
            UpdatePowerLed();
        }

        private void ApplyBrightness(float b)
        {
            if (_screenRuntimeMat != null)
            {
                Color baseCol = Color.Lerp(new Color(0.03f, 0.035f, 0.045f, 1f), Color.white, Mathf.Clamp01(b));
                if (_screenRuntimeMat.HasProperty("_BaseColor")) _screenRuntimeMat.SetColor("_BaseColor", baseCol);
                if (_screenRuntimeMat.HasProperty("_Color")) _screenRuntimeMat.SetColor("_Color", baseCol);

                if (b > 0.02f)
                {
                    _screenRuntimeMat.EnableKeyword("_EMISSION");
                    if (_screenRuntimeMat.HasProperty("_EmissionColor"))
                    {
                        _screenRuntimeMat.SetColor("_EmissionColor", Color.white * (1.35f * b));
                    }
                }
                else
                {
                    _screenRuntimeMat.DisableKeyword("_EMISSION");
                    if (_screenRuntimeMat.HasProperty("_EmissionColor"))
                    {
                        _screenRuntimeMat.SetColor("_EmissionColor", Color.black);
                    }
                }
            }

            if (screenAmbientLight != null)
            {
                screenAmbientLight.enabled = b > 0.03f;
                screenAmbientLight.intensity = 1.65f * b;
            }
        }

        private void UpdatePowerLed()
        {
            if (_ledRuntimeMat == null) return;
            Color c = _isOn ? LedActiveColor : LedStandbyColor;
            if (_ledRuntimeMat.HasProperty("_BaseColor")) _ledRuntimeMat.SetColor("_BaseColor", c);
            _ledRuntimeMat.EnableKeyword("_EMISSION");
            if (_ledRuntimeMat.HasProperty("_EmissionColor")) _ledRuntimeMat.SetColor("_EmissionColor", c * 2.5f);
        }

        /// <summary>
        /// Tạo ảnh nền Smart TV 4K thủ tục sắc nét (phong cảnh hoàng hôn biển núi + thanh giao diện Smart TV hiện đại).
        /// </summary>
        private static Texture2D GenerateSmartTVTexture(int seed)
        {
            const int w = 512;
            const int h = 288;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[w * h];
            bool cinemaTheme = (seed % 2) != 0;

            Color skyTop = cinemaTheme ? new Color(0.06f, 0.10f, 0.24f) : new Color(0.10f, 0.22f, 0.45f);
            Color skyMid = cinemaTheme ? new Color(0.28f, 0.16f, 0.42f) : new Color(0.92f, 0.48f, 0.28f);
            Color horizon = cinemaTheme ? new Color(0.14f, 0.68f, 0.82f) : new Color(1.00f, 0.80f, 0.42f);
            Color waterDeep = cinemaTheme ? new Color(0.04f, 0.08f, 0.16f) : new Color(0.08f, 0.16f, 0.28f);
            Color mountainCol = cinemaTheme ? new Color(0.05f, 0.07f, 0.14f) : new Color(0.14f, 0.12f, 0.20f);

            float sunX = cinemaTheme ? 0.62f : 0.36f;
            float sunY = 0.48f;

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / (w - 1);
                    Color col;

                    if (v >= 0.40f)
                    {
                        float sv = (v - 0.40f) / 0.60f;
                        col = sv < 0.45f
                            ? Color.Lerp(horizon, skyMid, sv / 0.45f)
                            : Color.Lerp(skyMid, skyTop, (sv - 0.45f) / 0.55f);

                        // Mặt trời / vầng sáng rạp phim trên đường chân trời
                        float dx = (u - sunX) * (16f / 9f);
                        float dy = v - sunY;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < 0.11f)
                        {
                            col = Color.Lerp(col, new Color(1f, 0.96f, 0.84f), Mathf.SmoothStep(0.11f, 0.04f, d));
                        }
                        else if (d < 0.35f)
                        {
                            col += horizon * (0.28f * (1f - d / 0.35f));
                        }

                        // Dãy núi nhấp nhô chân trời
                        float mH = 0.40f + 0.10f * Mathf.Sin(u * 9.5f + seed * 1.7f) * Mathf.Sin(u * 3.1f + 0.5f) + 0.05f * Mathf.Sin(u * 21f);
                        if (v < mH)
                        {
                            col = Color.Lerp(mountainCol, skyMid * 0.45f, Mathf.Clamp01((v - 0.40f) * 5f));
                        }
                    }
                    else
                    {
                        // Mặt nước phản chiếu lung linh
                        float wv = v / 0.40f;
                        col = Color.Lerp(waterDeep, horizon * 0.72f, wv * wv);
                        float shimmer = Mathf.Exp(-Mathf.Abs(u - sunX) * 14f) * (0.55f + 0.45f * Mathf.Sin(v * 90f + u * 20f));
                        col += horizon * (0.45f * shimmer * wv);
                    }

                    // Thanh giao diện Smart TV Apps ở mép dưới màn hình
                    if (v > 0.06f && v < 0.19f && u > 0.08f && u < 0.92f)
                    {
                        int cardIdx = Mathf.FloorToInt((u - 0.08f) / 0.14f);
                        float localU = ((u - 0.08f) % 0.14f) / 0.14f;
                        if (localU > 0.08f && localU < 0.92f)
                        {
                            Color cardTint = (cardIdx % 3) switch
                            {
                                0 => new Color(0.10f, 0.65f, 0.85f),
                                1 => new Color(0.88f, 0.42f, 0.24f),
                                _ => new Color(0.18f, 0.75f, 0.48f)
                            };
                            col = Color.Lerp(col, cardTint, 0.72f);
                        }
                    }

                    // Khung tối mảnh viền trên/dưới
                    if (v < 0.025f || v > 0.975f || u < 0.015f || u > 0.985f)
                    {
                        col *= 0.25f;
                    }

                    pixels[y * w + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
