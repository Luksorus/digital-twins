using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public class CityVerification : MonoBehaviour
{
    public CityWalkController player;
    public BoxCollider houseProbe;
    public BoxCollider benchProbe;
    public Transform roadRoot;
    public Transform blockRoot;
    readonly List<string> errors = new List<string>();
    string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../../practical-04-05/city-verification"));
    void OnEnable() { Application.logMessageReceived += OnLog; }
    void OnDisable() { Application.logMessageReceived -= OnLog; }
    void OnLog(string message, string stack, LogType type)
    { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); }
    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame && !player.verificationRunning)
            StartCoroutine(Run());
    }
    public void Begin() { if (!player.verificationRunning) StartCoroutine(Run()); }
    [Serializable] public class Result
    {
        public string utc, unity, graphics, scene;
        public int blocks, roadProbes, missingRoadHits, runtimeErrors;
        public float walkDistance, wallRemainingDistance, benchRemainingDistance, characterHeight, eyeHeight;
        public bool walkingPassed, wallCollisionPassed, benchCollisionPassed, roadContinuityPassed;
        public string[] errors;
    }
    IEnumerator Settle()
    {
        for (int i = 0; i < 30; i++) { player.Body.Move(Vector3.down * 5 * Time.deltaTime); yield return null; }
    }
    IEnumerator Move(Vector3 direction, float distance)
    {
        float moved = 0;
        while (moved < distance)
        {
            float step = Mathf.Min(4.2f * Time.deltaTime, distance - moved);
            player.Body.Move(direction * step + Vector3.down * 3 * Time.deltaTime);
            moved += step;
            yield return null;
        }
    }
    public IEnumerator Run()
    {
        Directory.CreateDirectory(Output);
        player.verificationRunning = true;
        player.showHelp = false;
        CityWalkController.ReleaseMouse();
        player.SetOverview(false);
        var result = new Result {utc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
            graphics = SystemInfo.graphicsDeviceType.ToString(), scene = gameObject.scene.path,
            blocks = blockRoot.childCount, characterHeight = player.Body.height,
            eyeHeight = player.walkingCamera.transform.localPosition.y};
        Physics.SyncTransforms();
        foreach (float line in new[] {-250f, -150f, -50f, 50f, 150f, 250f})
        {
            for (float p = -254; p <= 254; p += 2.5f)
            {
                foreach (var point in new[] {new Vector3(line, 3, p), new Vector3(p, 3, line)})
                {
                    result.roadProbes++;
                    if (!Physics.RaycastAll(point, Vector3.down, 5).Any(hit => hit.transform.IsChildOf(roadRoot)))
                        result.missingRoadHits++;
                }
            }
        }
        result.roadContinuityPassed = result.missingRoadHits == 0;
        player.Teleport(new Vector3(-143.5f, 0.5f, -32), 0);
        yield return Settle();
        var start = player.transform.position;
        yield return Move(Vector3.forward, 20);
        result.walkDistance = Vector3.Distance(new Vector3(start.x, 0, start.z), new Vector3(player.transform.position.x, 0, player.transform.position.z));
        result.walkingPassed = result.walkDistance > 19 && Mathf.Abs(player.transform.position.y - start.y) < 0.3f;

        var wall = houseProbe.bounds;
        player.Teleport(new Vector3(wall.center.x, 0.5f, wall.min.z - 6), 0);
        yield return Settle();
        yield return Move(Vector3.forward, 12);
        result.wallRemainingDistance = wall.min.z - player.transform.position.z;
        result.wallCollisionPassed = result.wallRemainingDistance > 0.24f && result.wallRemainingDistance < 0.7f;

        var bench = benchProbe.bounds;
        player.Teleport(new Vector3(bench.min.x - 4, 0.5f, bench.center.z), 90);
        yield return Settle();
        yield return Move(Vector3.right, 8);
        result.benchRemainingDistance = bench.min.x - player.transform.position.x;
        result.benchCollisionPassed = result.benchRemainingDistance > 0.24f && result.benchRemainingDistance < 0.7f;
        result.runtimeErrors = errors.Count;
        result.errors = errors.ToArray();
        File.WriteAllText(Path.Combine(Output, "physics-check.json"), JsonUtility.ToJson(result, true));

        player.SetOverview(true);
        yield return new WaitForSecondsRealtime(1.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(Output, "01-city-overview.png"));
        yield return new WaitForSecondsRealtime(0.7f);
        yield return Capture("02-residential-house", new Vector3(-100, 0.5f, -36), 0);
        yield return Capture("03-commercial-avenue", new Vector3(58, 0.5f, 112), 0);
        yield return Capture("04-central-park", new Vector3(0, 0.5f, -29), 0);
        yield return Capture("05-industrial-street", new Vector3(157, 0.5f, -106), 90);
        yield return Capture("06-station-reserve", new Vector3(0, 0.5f, 166), 0);
        yield return Capture("07-construction-reserve", new Vector3(200, 0.5f, -245), 0);
        result.runtimeErrors = errors.Count;
        result.errors = errors.ToArray();
        File.WriteAllText(Path.Combine(Output, "physics-check.json"), JsonUtility.ToJson(result, true));
        player.Teleport(new Vector3(-143.5f, 0.5f, -30), 0);
        yield return Settle();
        player.showHelp = true;
        player.verificationRunning = false;
        Debug.Log("VIRTUALCITY_CITY_CHECK " + JsonUtility.ToJson(result));
    }
    IEnumerator Capture(string name, Vector3 position, float yaw)
    {
        player.SetOverview(false);
        player.Teleport(position, yaw);
        yield return Settle();
        yield return new WaitForSecondsRealtime(1.2f);
        ScreenCapture.CaptureScreenshot(Path.Combine(Output, name + ".png"));
        yield return new WaitForSecondsRealtime(0.7f);
    }
    public IEnumerator CaptureOverviewOnly()
    {
        player.verificationRunning=true;
        player.showHelp=false;
        player.SetOverview(true);
        yield return new WaitForSecondsRealtime(3);
        ScreenCapture.CaptureScreenshot(Path.Combine(Output,"01-city-overview.png"));
        yield return new WaitForSecondsRealtime(1);
        player.SetOverview(false);
        player.showHelp=true;
        player.verificationRunning=false;
    }
    [Serializable] public class InputResult
    {
        public string utc, method;
        public float forwardDistance;
        public bool forwardPassed, overviewPassed, returnPassed;
    }
    public IEnumerator CheckInput()
    {
        var physicalKeyboard=Keyboard.current;
        var keyboard=InputSystem.AddDevice<Keyboard>("City verification keyboard");
        var result=new InputResult{utc=DateTime.UtcNow.ToString("O"),method="Synthetic keyboard states through Unity Input System in real Play Mode"};
        player.verificationRunning=true;
        player.SetOverview(false);
        player.Teleport(new Vector3(-143.5f,0.5f,-32),0);
        yield return Settle();
        try
        {
            keyboard.MakeCurrent();
            var start=player.transform.position;
            player.verificationRunning=false;
            float until=Time.realtimeSinceStartup+1.2f;
            while(Time.realtimeSinceStartup<until)
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
            result.forwardDistance=Vector3.Distance(start,player.transform.position);
            result.forwardPassed=result.forwardDistance>3.5f;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Tab));
            yield return null;yield return null;yield return null;
            result.overviewPassed=player.Overview;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Tab));
            yield return null;yield return null;yield return null;
            result.returnPassed=!player.Overview;
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            if(physicalKeyboard!=null)physicalKeyboard.MakeCurrent();
            player.SetOverview(false);
            player.verificationRunning=false;
            CityWalkController.ReleaseMouse();
        }
        File.WriteAllText(Path.Combine(Output,"input-check.json"),JsonUtility.ToJson(result,true));
        Debug.Log("VIRTUALCITY_INPUT_CHECK "+JsonUtility.ToJson(result));
    }
}
