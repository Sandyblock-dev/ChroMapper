using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;

public sealed class QuestVRRuntime : MonoBehaviour
{
    private const float CanvasDistance = 1.6f;
    private const float CanvasScale = 0.0015f;
    private const float RayLength = 8f;
    private const float DragThreshold = 8f;

    private static QuestVRRuntime instance;

    private readonly List<RaycastResult> raycastResults = new();
    private Canvas[] uiCanvases = new Canvas[0];
    private GraphicRaycaster[] uiRaycasters = new GraphicRaycaster[0];
    private Camera vrCamera;
    private EventSystem eventSystem;
    private PointerEventData raycastEventData;
    private Vector3 cameraOrigin;
    private Quaternion cameraOriginRotation;
    private bool configureScene;
    private float nextCanvasRefreshTime;

    private PointerState leftPointer;
    private PointerState rightPointer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateForQuest()
    {
        if (Application.platform != RuntimePlatform.Android || instance != null)
            return;

        var runtime = new GameObject(nameof(QuestVRRuntime));
        DontDestroyOnLoad(runtime);
        instance = runtime.AddComponent<QuestVRRuntime>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        leftPointer = new PointerState(-101, new Color(0.25f, 0.8f, 1f));
        rightPointer = new PointerState(-102, new Color(1f, 0.65f, 0.2f));
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        configureScene = true;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        configureScene = true;
    }

    private void LateUpdate()
    {
        if (!XRSettings.isDeviceActive)
            return;

        if (configureScene && ConfigureScene())
        {
            configureScene = false;
        }

        if (vrCamera == null || !vrCamera.isActiveAndEnabled)
            return;

        if (Time.unscaledTime >= nextCanvasRefreshTime)
            RefreshCanvases();

        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        var headPosition = Vector3.zero;
        var headRotation = Quaternion.identity;
        head.TryGetFeatureValue(CommonUsages.devicePosition, out headPosition);
        head.TryGetFeatureValue(CommonUsages.deviceRotation, out headRotation);

        vrCamera.transform.SetPositionAndRotation(
            cameraOrigin + cameraOriginRotation * headPosition,
            cameraOriginRotation * headRotation);

        UpdatePointer(leftPointer, XRNode.LeftHand);
        UpdatePointer(rightPointer, XRNode.RightHand);
    }

    private bool ConfigureScene()
    {
        vrCamera = Camera.main;
        eventSystem = FindObjectOfType<EventSystem>();
        if (vrCamera == null || eventSystem == null)
            return false;

        cameraOrigin = vrCamera.transform.position;
        cameraOriginRotation = vrCamera.transform.rotation;
        raycastEventData = new PointerEventData(eventSystem);
        leftPointer.Initialize(eventSystem);
        rightPointer.Initialize(eventSystem);
        RefreshCanvases();
        leftPointer.Reset();
        rightPointer.Reset();
        return true;
    }

    private void RefreshCanvases()
    {
        uiCanvases = FindObjectsOfType<Canvas>();
        uiRaycasters = new GraphicRaycaster[uiCanvases.Length];
        nextCanvasRefreshTime = Time.unscaledTime + 1f;
        for (var i = 0; i < uiCanvases.Length; i++)
        {
            var canvas = uiCanvases[i];
            if (canvas == null)
                continue;

            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                var isRootCanvas = canvas.rootCanvas == canvas;
                var scaler = canvas.GetComponent<CanvasScaler>();
                var referenceResolution = scaler != null
                    ? scaler.referenceResolution
                    : new Vector2(Screen.width, Screen.height);

                canvas.renderMode = RenderMode.WorldSpace;
                if (isRootCanvas)
                {
                    canvas.overrideSorting = true;
                    canvas.transform.SetParent(vrCamera.transform, false);
                    canvas.transform.localPosition = Vector3.forward * (CanvasDistance + canvas.sortingOrder * 0.001f);
                    canvas.transform.localRotation = Quaternion.identity;
                    canvas.transform.localScale = Vector3.one * CanvasScale;

                    var rectTransform = canvas.transform as RectTransform;
                    if (rectTransform != null)
                        rectTransform.sizeDelta = referenceResolution;
                }
            }

            canvas.worldCamera = vrCamera;

            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            if (raycaster == null)
                raycaster = canvas.gameObject.AddComponent<GraphicRaycaster>();
            uiRaycasters[i] = raycaster;
        }
    }

    private void UpdatePointer(PointerState pointer, XRNode node)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        var trackedPosition = Vector3.zero;
        var trackedRotation = Quaternion.identity;
        var hasPose = device.isValid
            && device.TryGetFeatureValue(CommonUsages.devicePosition, out trackedPosition)
            && device.TryGetFeatureValue(CommonUsages.deviceRotation, out trackedRotation);

        var triggerPressed = device.isValid
            && device.TryGetFeatureValue(CommonUsages.triggerButton, out var pressed)
            && pressed;

        if (!hasPose || eventSystem == null)
        {
            pointer.HandleMissing();
            pointer.line.enabled = false;
            return;
        }

        var origin = cameraOrigin + cameraOriginRotation * trackedPosition;
        var direction = cameraOriginRotation * trackedRotation * Vector3.forward;
        var ray = new Ray(origin, direction);
        var hit = RaycastCanvases(ray, out var result);

        pointer.line.enabled = true;
        pointer.line.SetPosition(0, origin);
        pointer.line.SetPosition(1, hit ? result.worldPosition : origin + direction * RayLength);

        var screenPosition = vrCamera.WorldToScreenPoint(
            hit ? result.worldPosition : origin + direction * RayLength);
        pointer.UpdatePointer(hit ? result : default, screenPosition, triggerPressed);
    }

    private bool RaycastCanvases(Ray ray, out RaycastResult closestResult)
    {
        closestResult = default;
        var closestDistance = RayLength;
        var found = false;

        for (var i = 0; i < uiCanvases.Length; i++)
        {
            var canvas = uiCanvases[i];
            if (canvas == null || !canvas.isActiveAndEnabled || canvas.worldCamera == null)
                continue;

            var normal = canvas.transform.forward;
            var denominator = Vector3.Dot(ray.direction, normal);
            if (Mathf.Abs(denominator) < 0.0001f)
                continue;

            var planeDistance = Vector3.Dot(canvas.transform.position - ray.origin, normal) / denominator;
            if (planeDistance <= 0f || planeDistance >= closestDistance)
                continue;

            var planePoint = ray.GetPoint(planeDistance);
            var screenPoint = canvas.worldCamera.WorldToScreenPoint(planePoint);
            if (screenPoint.z <= 0f)
                continue;

            raycastEventData.position = screenPoint;
            var raycaster = uiRaycasters[i];
            if (raycaster == null)
                continue;

            raycastResults.Clear();
            raycaster.Raycast(raycastEventData, raycastResults);
            foreach (var result in raycastResults)
            {
                if (result.gameObject == null)
                    continue;

                var distance = Vector3.Dot(result.worldPosition - ray.origin, ray.direction);
                var offRay = Vector3.Distance(result.worldPosition, ray.GetPoint(distance));
                if (distance <= 0f || distance >= closestDistance || offRay > 0.05f)
                    continue;

                closestDistance = distance;
                closestResult = result;
                found = true;
            }
        }

        return found;
    }

    private sealed class PointerState
    {
        private readonly int pointerId;
        private PointerEventData eventData;
        private bool isPressed;
        private bool isDragging;
        private GameObject pointerPress;
        private GameObject pointerDrag;
        private Vector2 previousPosition;

        public readonly LineRenderer line;

        public PointerState(int pointerId, Color color)
        {
            this.pointerId = pointerId;

            var lineObject = new GameObject($"QuestLaser-{pointerId}");
            lineObject.transform.SetParent(QuestVRRuntime.instance.transform, false);
            line = lineObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = 0.004f;
            line.endWidth = 0.001f;
            line.startColor = color;
            line.endColor = new Color(color.r, color.g, color.b, 0.25f);
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.enabled = false;
        }

        public void Initialize(EventSystem system)
        {
            eventData = new PointerEventData(system)
            {
                pointerId = pointerId,
                button = PointerEventData.InputButton.Left
            };
        }

        public void UpdatePointer(RaycastResult raycast, Vector2 position, bool pressed)
        {
            eventData.delta = position - previousPosition;
            previousPosition = position;
            eventData.position = position;
            eventData.pointerCurrentRaycast = raycast;
            ExecuteEvents.HandlePointerExitAndEnter(eventData, raycast.gameObject);

            if (pressed && !isPressed)
                Press();
            else if (!pressed && isPressed)
                Release();

            if (isPressed)
                Drag();
        }

        public void Reset()
        {
            isPressed = false;
            isDragging = false;
            pointerPress = null;
            pointerDrag = null;
            previousPosition = Vector2.zero;
            if (eventData != null)
            {
                eventData.pointerPress = null;
                eventData.pointerDrag = null;
                eventData.pointerEnter = null;
                eventData.eligibleForClick = false;
            }
            line.enabled = false;
        }

        public void HandleMissing()
        {
            if (eventData == null)
                return;

            ExecuteEvents.HandlePointerExitAndEnter(eventData, null);
            eventData.pointerCurrentRaycast = default;
            if (isPressed)
                Release();
        }

        private void Press()
        {
            isPressed = true;
            isDragging = false;
            eventData.pressPosition = eventData.position;
            eventData.pointerPressRaycast = eventData.pointerCurrentRaycast;
            eventData.eligibleForClick = true;
            eventData.dragging = false;
            eventData.clickCount = 1;
            eventData.clickTime = Time.unscaledTime;

            pointerPress = ExecuteEvents.ExecuteHierarchy(
                eventData.pointerCurrentRaycast.gameObject,
                eventData,
                ExecuteEvents.pointerDownHandler);
            if (pointerPress == null)
                pointerPress = ExecuteEvents.GetEventHandler<IPointerClickHandler>(
                    eventData.pointerCurrentRaycast.gameObject);

            pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(
                eventData.pointerCurrentRaycast.gameObject);
            if (pointerDrag != null)
                ExecuteEvents.Execute(pointerDrag, eventData, ExecuteEvents.initializePotentialDrag);
        }

        private void Drag()
        {
            if (pointerDrag == null)
                return;

            if (!isDragging && Vector2.Distance(eventData.pressPosition, eventData.position) > DragThreshold)
            {
                ExecuteEvents.Execute(pointerDrag, eventData, ExecuteEvents.beginDragHandler);
                isDragging = true;
                eventData.dragging = true;
                eventData.eligibleForClick = false;
            }

            if (isDragging)
                ExecuteEvents.Execute(pointerDrag, eventData, ExecuteEvents.dragHandler);
        }

        private void Release()
        {
            isPressed = false;
            ExecuteEvents.Execute(pointerPress, eventData, ExecuteEvents.pointerUpHandler);

            var clickHandler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(
                eventData.pointerCurrentRaycast.gameObject);
            if (eventData.eligibleForClick && pointerPress == clickHandler)
                ExecuteEvents.Execute(pointerPress, eventData, ExecuteEvents.pointerClickHandler);
            else if (isDragging && pointerDrag != null)
                ExecuteEvents.ExecuteHierarchy(
                    eventData.pointerCurrentRaycast.gameObject,
                    eventData,
                    ExecuteEvents.dropHandler);

            if (isDragging && pointerDrag != null)
                ExecuteEvents.Execute(pointerDrag, eventData, ExecuteEvents.endDragHandler);

            eventData.eligibleForClick = false;
            eventData.dragging = false;
            pointerPress = null;
            pointerDrag = null;
            isDragging = false;
        }
    }
}
