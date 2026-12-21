using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Theme = CountryGovernmentTheme;

[RequireComponent(typeof(RawImage))]
public sealed class CountryBuildingPreview : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const float DefaultYaw = 32f, DefaultPitch = 22f, MinPitch = 12f, MaxPitch = 42f;
    private const float DragSpeed = 0.42f, PitchSpeed = 0.24f, IdleSpeed = 9f, IdleDelay = 2.6f, Damping = 6f;
    private const float FieldOfView = 30f;
    private const int MinSize = 256, MaxSize = 1024, ResizeStep = 16;
    private static readonly Vector3 StageOrigin = new(-4000f, -4000f, -4000f);

    private RawImage _image;
    private RectTransform _rect;
    private Transform _stage, _pivot;
    private Camera _camera;
    private RenderTexture _texture;
    private GameObject _currentPrefab, _model, _pedestal;
    private Mesh _plinthMesh, _ringMesh;
    private Material _plinthMat, _ringMat;
    private float _radius = 12f, _centerY = 6f;
    private float _yaw = DefaultYaw, _pitch = DefaultPitch, _yawVelocity, _idleTimer;
    private bool _dragging, _dirty = true;
    private int _texW, _texH;

    public GameObject CurrentPrefab => _currentPrefab;
    public float Yaw => _yaw;
    public float Pitch => _pitch;

    private void Awake() => EnsureUi();

    private void EnsureUi()
    {
        if (_image != null) return;
        _image = GetComponent<RawImage>();
        _rect = (RectTransform)transform;
        _image.raycastTarget = true;
        _image.color = Color.white;
    }

    public void Show(GameObject prefab, bool resetAngle = true)
    {
        EnsureUi();
        bool changed = _currentPrefab != prefab;
        if (prefab == null)
        {
            ClearModel();
            _currentPrefab = null;
            _image.texture = null;
            _image.enabled = false;
            SetStageActive(false);
            return;
        }

        EnsureStage();
        SetStageActive(isActiveAndEnabled);
        _image.enabled = true;
        if (changed || _model == null)
        {
            ClearModel();
            _currentPrefab = prefab;
            _model = Instantiate(prefab, _pivot);
            _model.name = "PreviewModel";
            SetHideFlags(_model);
            NormalizeModel(_model);
            if (resetAngle)
            {
                _yaw = DefaultYaw;
                _pitch = DefaultPitch;
                _yawVelocity = 0f;
                _idleTimer = 0f;
            }
            _dirty = true;
        }
        else if (resetAngle)
        {
            _yaw = DefaultYaw;
            _pitch = DefaultPitch;
            _yawVelocity = 0f;
            _idleTimer = 0f;
            _dirty = true;
        }
        RenderNow();
    }

    public void SetAngles(float yaw, float pitch)
    {
        _yaw = yaw;
        _pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
        _yawVelocity = 0f;
        _idleTimer = IdleDelay;
        _dirty = true;
        RenderNow();
    }

    public void RenderNow()
    {
        EnsureUi();
        if (_model == null) return;
        EnsureStage();
        if (_stage != null && !_stage.gameObject.activeSelf && isActiveAndEnabled) _stage.gameObject.SetActive(true);
        UpdateTexture();
        if (_texture == null) return;
        UpdateCamera();
        _camera.targetTexture = _texture;
        _camera.Render();
        _image.texture = _texture;
        _dirty = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _yawVelocity = 0f;
        _idleTimer = IdleDelay;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _dragging = true;
        _yawVelocity = 0f;
        _idleTimer = IdleDelay;
    }

    public void OnDrag(PointerEventData eventData)
    {
        _yaw += eventData.delta.x * DragSpeed;
        _pitch = Mathf.Clamp(_pitch - eventData.delta.y * PitchSpeed, MinPitch, MaxPitch);
        _yawVelocity = eventData.delta.x * DragSpeed * 42f;
        _idleTimer = IdleDelay;
        _dirty = true;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        _dragging = false;
        _idleTimer = IdleDelay;
    }

    private void OnEnable()
    {
        if (_model != null)
        {
            SetStageActive(true);
            _dirty = true;
        }
    }

    private void OnDisable()
    {
        _dragging = false;
        _yawVelocity = 0f;
        SetStageActive(false);
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || _model == null) return;
        float dt = Time.unscaledDeltaTime;
        if (!_dragging)
        {
            if (Mathf.Abs(_yawVelocity) > 0.25f)
            {
                _yaw += _yawVelocity * dt;
                _yawVelocity *= Mathf.Exp(-Damping * dt);
                _dirty = true;
            }
            else if (_idleTimer > 0f)
            {
                _idleTimer -= dt;
            }
            else
            {
                _yaw += IdleSpeed * dt;
                _dirty = true;
            }
        }
        int w = TargetPixels(_rect.rect.width * CanvasScale());
        int h = TargetPixels(_rect.rect.height * CanvasScale());
        if (Mathf.Abs(w - _texW) >= ResizeStep || Mathf.Abs(h - _texH) >= ResizeStep) _dirty = true;
        if (_dirty) RenderNow();
    }

    private void EnsureStage()
    {
        if (_stage != null) return;
        var root = new GameObject("CountryBuildingPreviewStage");
        root.hideFlags = HideFlags.DontSave;
        SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        root.transform.position = StageOrigin;
        _stage = root.transform;

        var pivot = new GameObject("Pivot");
        pivot.hideFlags = HideFlags.DontSave;
        pivot.transform.SetParent(_stage, false);
        _pivot = pivot.transform;

        var camGo = new GameObject("PreviewCamera", typeof(Camera));
        camGo.hideFlags = HideFlags.DontSave;
        camGo.transform.SetParent(_stage, false);
        _camera = camGo.GetComponent<Camera>();
        _camera.enabled = false;
        _camera.scene = gameObject.scene;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        _camera.fieldOfView = FieldOfView;
        _camera.nearClipPlane = 0.5f;
        _camera.farClipPlane = 400f;
        _camera.allowHDR = false;
        _camera.allowMSAA = false;

        var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
        urp.renderPostProcessing = false;
        urp.renderShadows = false;
        urp.antialiasing = AntialiasingMode.None;
    }

    private void NormalizeModel(GameObject model)
    {
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        var renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            _radius = 10f;
            _centerY = 5f;
            return;
        }
        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        var offset = new Vector3(
            _pivot.position.x - bounds.center.x,
            _pivot.position.y - bounds.min.y,
            _pivot.position.z - bounds.center.z);
        model.transform.position += offset;

        float footRadius = Mathf.Sqrt(bounds.extents.x * bounds.extents.x + bounds.extents.z * bounds.extents.z);
        float pedestalRadius = Mathf.Max(6f, footRadius * 1.08f);
        float pedestalHeight = Mathf.Max(0.45f, pedestalRadius * 0.06f);
        BuildPedestal(pedestalRadius, pedestalHeight);

        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        bounds.Encapsulate(new Bounds(_pivot.position - new Vector3(0f, pedestalHeight * 0.5f, 0f),
            new Vector3(pedestalRadius * 2f, pedestalHeight, pedestalRadius * 2f)));

        _centerY = bounds.center.y - _pivot.position.y;
        _radius = bounds.extents.magnitude * 0.88f;
    }

    private void BuildPedestal(float radius, float height)
    {
        if (_pedestal != null) DestroySafe(_pedestal);
        if (_plinthMesh != null) DestroySafe(_plinthMesh);
        if (_ringMesh != null) DestroySafe(_ringMesh);

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (_plinthMat == null && shader != null)
        {
            _plinthMat = new Material(shader) { hideFlags = HideFlags.DontSave };
            _plinthMat.SetColor("_BaseColor", new Color32(58, 70, 86, 255));
            _plinthMat.SetFloat("_Smoothness", 0.22f);
            _plinthMat.SetFloat("_Metallic", 0.08f);
        }
        if (_ringMat == null && shader != null)
        {
            _ringMat = new Material(shader) { hideFlags = HideFlags.DontSave };
            _ringMat.SetColor("_BaseColor", Theme.Accent);
            _ringMat.SetFloat("_Smoothness", 0.48f);
            _ringMat.SetFloat("_Metallic", 0.65f);
        }

        _pedestal = new GameObject("Pedestal") { hideFlags = HideFlags.DontSave };
        _pedestal.transform.SetParent(_pivot, false);

        _plinthMesh = CreateDiscMesh(radius, height, 48);
        var plinth = new GameObject("Plinth", typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
        plinth.transform.SetParent(_pedestal.transform, false);
        plinth.GetComponent<MeshFilter>().sharedMesh = _plinthMesh;
        plinth.GetComponent<MeshRenderer>().sharedMaterial = _plinthMat;

        _ringMesh = CreateRingMesh(radius * 0.96f, radius * 1.005f, height * 0.22f, 48);
        var ring = new GameObject("Rim", typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
        ring.transform.SetParent(_pedestal.transform, false);
        ring.transform.localPosition = new Vector3(0f, -height * 0.1f, 0f);
        ring.GetComponent<MeshFilter>().sharedMesh = _ringMesh;
        ring.GetComponent<MeshRenderer>().sharedMaterial = _ringMat;
    }

    private void UpdateCamera()
    {
        float aspect = Mathf.Max(0.35f, _texW / Mathf.Max(1f, _texH));
        _camera.aspect = aspect;
        float vHalf = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
        float hHalf = vHalf * aspect;
        float halfAngle = Mathf.Atan(Mathf.Min(vHalf, hHalf));
        float dist = (_radius / Mathf.Max(0.15f, Mathf.Sin(halfAngle))) * 0.96f;

        var target = _pivot.position + new Vector3(0f, _centerY - _radius * 0.07f, 0f);
        var rot = Quaternion.Euler(_pitch, _yaw, 0f);
        _camera.transform.position = target + rot * new Vector3(0f, 0f, -dist);
        _camera.transform.LookAt(target);
        _camera.nearClipPlane = Mathf.Max(0.5f, dist * 0.1f);
        _camera.farClipPlane = dist + _radius * 4f + 40f;
    }

    private void UpdateTexture()
    {
        float scale = CanvasScale();
        int w = TargetPixels(_rect.rect.width * scale);
        int h = TargetPixels(_rect.rect.height * scale);
        if (_texture != null && _texW == w && _texH == h) return;

        ReleaseTexture();
        _texW = w;
        _texH = h;
        _texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
        {
            hideFlags = HideFlags.DontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false,
            antiAliasing = 1
        };
        _texture.Create();
    }

    private float CanvasScale()
    {
        var canvas = GetComponentInParent<Canvas>();
        return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
    }

    private static int TargetPixels(float raw)
        => raw <= 1f ? 512 : Mathf.Clamp(Mathf.RoundToInt(raw), MinSize, MaxSize);

    private void SetStageActive(bool active)
    {
        if (_stage != null && _stage.gameObject.activeSelf != active) _stage.gameObject.SetActive(active);
    }

    private void ClearModel()
    {
        if (_model != null)
        {
            _model.SetActive(false);
            _model.transform.SetParent(null, false);
            DestroySafe(_model);
            _model = null;
        }
        if (_pedestal != null)
        {
            _pedestal.SetActive(false);
            _pedestal.transform.SetParent(null, false);
            DestroySafe(_pedestal);
            _pedestal = null;
        }
    }

    private void ReleaseTexture()
    {
        if (_camera != null) _camera.targetTexture = null;
        if (_texture == null) return;
        _texture.Release();
        DestroySafe(_texture);
        _texture = null;
    }

    private static void SetHideFlags(GameObject go)
    {
        go.hideFlags = HideFlags.DontSave;
        foreach (Transform child in go.transform) SetHideFlags(child.gameObject);
    }

    private static void DestroySafe(Object target)
    {
        if (target == null) return;
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }

    private void OnDestroy()
    {
        ClearModel();
        ReleaseTexture();
        if (_plinthMesh != null) DestroySafe(_plinthMesh);
        if (_ringMesh != null) DestroySafe(_ringMesh);
        if (_plinthMat != null) DestroySafe(_plinthMat);
        if (_ringMat != null) DestroySafe(_ringMat);
        if (_stage != null) DestroySafe(_stage.gameObject);
    }

    private static Mesh CreateDiscMesh(float radius, float height, int segments)
    {
        var mesh = new Mesh { hideFlags = HideFlags.DontSave, name = "PreviewPlinth" };
        float topY = -0.04f;
        float bottomY = topY - height;
        float bevelR = radius * 0.965f;
        int ringCount = segments + 1;
        var verts = new Vector3[2 + ringCount * 3];
        var norms = new Vector3[verts.Length];
        var tris = new System.Collections.Generic.List<int>(segments * 12);

        verts[0] = new Vector3(0f, topY, 0f);
        norms[0] = Vector3.up;
        verts[1] = new Vector3(0f, bottomY, 0f);
        norms[1] = Vector3.down;

        int topRing = 2;
        int midRing = topRing + ringCount;
        int botRing = midRing + ringCount;
        for (int i = 0; i <= segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            verts[topRing + i] = new Vector3(c * bevelR, topY, s * bevelR);
            norms[topRing + i] = Vector3.up;
            verts[midRing + i] = new Vector3(c * radius, topY - height * 0.25f, s * radius);
            norms[midRing + i] = new Vector3(c, 0.35f, s).normalized;
            verts[botRing + i] = new Vector3(c * radius, bottomY, s * radius);
            norms[botRing + i] = new Vector3(c, -0.15f, s).normalized;
        }
        for (int i = 0; i < segments; i++)
        {
            tris.Add(0); tris.Add(topRing + i + 1); tris.Add(topRing + i);
            tris.Add(topRing + i); tris.Add(topRing + i + 1); tris.Add(midRing + i + 1);
            tris.Add(topRing + i); tris.Add(midRing + i + 1); tris.Add(midRing + i);
            tris.Add(midRing + i); tris.Add(midRing + i + 1); tris.Add(botRing + i + 1);
            tris.Add(midRing + i); tris.Add(botRing + i + 1); tris.Add(botRing + i);
            tris.Add(1); tris.Add(botRing + i); tris.Add(botRing + i + 1);
        }
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh CreateRingMesh(float innerR, float outerR, float height, int segments)
    {
        var mesh = new Mesh { hideFlags = HideFlags.DontSave, name = "PreviewPlinthRim" };
        int count = (segments + 1) * 2;
        var verts = new Vector3[count * 2];
        var tris = new System.Collections.Generic.List<int>(segments * 12);
        float topY = 0f, botY = -height;
        for (int i = 0; i <= segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            int idx = i * 2;
            verts[idx] = new Vector3(c * innerR, topY, s * innerR);
            verts[idx + 1] = new Vector3(c * outerR, topY, s * outerR);
            verts[count + idx] = new Vector3(c * outerR, topY, s * outerR);
            verts[count + idx + 1] = new Vector3(c * outerR, botY, s * outerR);
        }
        for (int i = 0; i < segments; i++)
        {
            int a = i * 2, b = (i + 1) * 2;
            tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
            tris.Add(a); tris.Add(b); tris.Add(b + 1);
            int oa = count + a, ob = count + b;
            tris.Add(oa); tris.Add(ob + 1); tris.Add(oa + 1);
            tris.Add(oa); tris.Add(ob); tris.Add(ob + 1);
        }
        mesh.vertices = verts;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
