using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class CityWalkController : MonoBehaviour
{
    public Camera walkingCamera;
    public Camera overviewCamera;
    public float walkingSpeed = 4.2f;
    public float sprintSpeed = 7f;
    public bool verificationRunning;
    public bool showHelp = true;
    public bool Overview { get; private set; }
    public CharacterController Body => GetComponent<CharacterController>();
    float pitch;
    float verticalSpeed;

    void Start() { SetOverview(false); ReleaseMouse(); }
    void Update()
    {
        if (verificationRunning) return;
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null) return;
        if (keyboard.tabKey.wasPressedThisFrame) SetOverview(!Overview);
        if (keyboard.f1Key.wasPressedThisFrame) showHelp = !showHelp;
        if (keyboard.escapeKey.wasPressedThisFrame) ReleaseMouse();
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && !Overview)
        { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (Overview) return;
        if (Cursor.lockState == CursorLockMode.Locked && mouse != null)
        {
            var delta = mouse.delta.ReadValue() * 0.09f;
            transform.Rotate(0, delta.x, 0);
            pitch = Mathf.Clamp(pitch - delta.y, -85, 85);
            walkingCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
        var axis = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
            (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
        var direction = transform.right * axis.x + transform.forward * axis.y;
        direction = Vector3.ClampMagnitude(direction, 1);
        if (Body.isGrounded && verticalSpeed < 0) verticalSpeed = -2;
        if (Body.isGrounded && keyboard.spaceKey.wasPressedThisFrame) verticalSpeed = 5.2f;
        verticalSpeed += Physics.gravity.y * Time.deltaTime;
        float speed = keyboard.leftShiftKey.isPressed ? sprintSpeed : walkingSpeed;
        Body.Move((direction * speed + Vector3.up * verticalSpeed) * Time.deltaTime);
        if (transform.position.y < -15) Teleport(new Vector3(-143.5f, 0.4f, -30), 0);
    }
    public void SetOverview(bool enabled)
    {
        Overview = enabled;
        walkingCamera.enabled = !enabled;
        overviewCamera.enabled = enabled;
        // Distant city inspection must not be hidden by the pedestrian distance fog.
        RenderSettings.fog = !enabled;
        if (enabled) ReleaseMouse();
    }
    public void Teleport(Vector3 position, float yaw)
    {
        Body.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        pitch = 0;
        verticalSpeed = 0;
        walkingCamera.transform.localRotation = Quaternion.identity;
        Body.enabled = true;
        Physics.SyncTransforms();
    }
    public static void ReleaseMouse() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    void OnDisable() { ReleaseMouse(); }
    void OnGUI()
    {
        if (!showHelp) return;
        GUI.Box(new Rect(18, 18, 550, 93), GUIContent.none);
        var title = new GUIStyle(GUI.skin.label) {fontSize = 19, fontStyle = FontStyle.Bold};
        GUI.Label(new Rect(34, 26, 520, 28), Overview ? "VIRTUALCITY  /  Обзор города" : "VIRTUALCITY  /  Прогулка по городу", title);
        GUI.Label(new Rect(34, 56, 520, 22), "WASD — движение   Shift — быстрее   Space — прыжок   Tab — обзор");
        GUI.Label(new Rect(34, 78, 520, 22), "Щелчок — осмотр мышью   Esc — освободить мышь   F1 — скрыть подсказку");
    }
}
