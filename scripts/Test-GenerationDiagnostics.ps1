$ErrorActionPreference = 'Stop'
$modRoot = Split-Path $PSScriptRoot -Parent
$gameRoot = Split-Path (Split-Path $modRoot -Parent) -Parent
$loggerSource = Get-Content (Join-Path $modRoot 'CSharp/Client/WardrobeFileLogger.cs') -Raw
$loggerSource = $loggerSource -replace '(?m)^using .*\r?\n', ''

# Compile the actual logger against controlled game state; do not start the game.
$stubsAndChecks = @'
using System;
using System.IO;
using System.Text;
using Barotrauma;
namespace Barotrauma
{
    public class GameMain
    {
        public static GameMain Instance = new GameMain();
        public static System.Threading.Thread MainThread = System.Threading.Thread.CurrentThread;
        public static bool FailRead;
        private static GameSession session = new GameSession();
        public static GameSession GameSession
        {
            get { if (FailRead) throw new Exception("test state unavailable"); return session; }
        }
        public bool LoadingScreenOpen = true;
    }
    public class GameSession { public bool IsRunning; public bool RoundEnding; }
    public static class Rand { public static int ThreadId; }
    public class Item { public ItemPrefab Prefab = new ItemPrefab(); public ushort ID = 42; }
    public class ItemPrefab { public string Identifier = "test-cap"; }
}
namespace BaroWardrobeSwitcher
{
    public static class WardrobePersistence
    {
        public static string DirectoryPath;
        public static string GetStorageDirectory() { return DirectoryPath; }
    }
    public static class GenerationDiagnosticsChecks
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
        public static void Run(string directory)
        {
            WardrobePersistence.DirectoryPath = directory;
            Rand.ThreadId = Environment.CurrentManagedThreadId + 1000;
            var state = WardrobeFileLogger.BeginWearable(new Item());
            var failure = new InvalidOperationException("original failure");
            Check(Object.ReferenceEquals(WardrobeFileLogger.EndWearable(state, failure), failure),
                "Finalizer must preserve the original exception");
            WardrobeFileLogger.FashionCaptureId = 77;
            state = WardrobeFileLogger.BeginWearable(new Item());
            Check(WardrobeFileLogger.EndWearable(state, null) == null, "Successful constructor changed");
            long otherThreadCapture = -1;
            var thread = new System.Threading.Thread(() => otherThreadCapture = WardrobeFileLogger.FashionCaptureId);
            thread.Start(); thread.Join();
            Check(otherThreadCapture == 0, "Capture identity leaked across threads");
            WardrobeFileLogger.FashionCaptureId = 0;
            WardrobeFileLogger.ObserveGenerationState();
            string path = WardrobeFileLogger.GetPath();
            long length = new FileInfo(path).Length;
            WardrobeFileLogger.ObserveGenerationState();
            Check(new FileInfo(path).Length == length, "Unchanged state flooded the log");
            GameMain.Instance.LoadingScreenOpen = false;
            WardrobeFileLogger.ObserveGenerationState();
            Check(new FileInfo(path).Length > length, "Loading transition was not logged");
            GameMain.FailRead = true;
            state = WardrobeFileLogger.BeginWearable(null);
            Check(Object.ReferenceEquals(WardrobeFileLogger.EndWearable(state, failure), failure),
                "Unavailable game state interrupted cleanup");
            WardrobeFileLogger.TraceGeneration("unavailable", "test");
            GameMain.FailRead = false;
            WardrobeFileLogger.TraceGeneration("after-error", "test");
            string log = File.ReadAllText(path);
            Check(log.Contains("source=non-wardrobe") && log.Contains("source=wardrobe"), "Missing source distinction");
            Check(log.Contains("randConflict=True"), "Missing thread conflict evidence");
            Check(log.Contains("capture=77"), "Missing capture correlation");
            Check(log.Contains("result=InvalidOperationException: original failure"), "Missing constructor failure");
            Check(log.Contains("after-error test") && !log.Contains("activeWearables=-"), "Constructor count corrupted");
            string last = log.Substring(log.LastIndexOf("after-error test", StringComparison.Ordinal));
            Check(last.Contains("activeWearables=0"), "Constructor count leaked after failure");
            Check(Rand.ThreadId == Environment.CurrentManagedThreadId + 1000, "Diagnostics modified Rand.ThreadId");
        }
    }
}
'@
Add-Type -TypeDefinition ($stubsAndChecks + "`n" + $loggerSource)
$testDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ('wardrobe-diagnostics-' + [guid]::NewGuid())
try {
    [BaroWardrobeSwitcher.GenerationDiagnosticsChecks]::Run($testDirectory)
    Write-Output 'PASS: constructor correlation, source/thread isolation, original exception, state deduplication, unavailable state, no Rand mutation.'
}
finally {
    $testLog = Join-Path $testDirectory 'WardrobeClient.log'
    if (Test-Path -LiteralPath $testLog) { Remove-Item -LiteralPath $testLog }
    if (Test-Path -LiteralPath $testDirectory) { Remove-Item -LiteralPath $testDirectory }
}

Add-Type -Path (Join-Path $gameRoot 'MoonSharp.Interpreter.dll')
$clientSource = Get-Content (Join-Path $modRoot 'Lua/WardrobeSwitcher.lua') -Raw
$script = [MoonSharp.Interpreter.Script]::new()
$null = $script.LoadString($clientSource)
$traceStart = $clientSource.IndexOf('function Helpers.traceGeneration(')
$traceEnd = $clientSource.IndexOf('function Helpers.clientLogPath()', $traceStart)
$traceFunction = $clientSource.Substring($traceStart, $traceEnd - $traceStart)
$luaChecks = @'
local Helpers = {}
local globalTick = 1
local initialEquipGateActive = true
local messages = {}
local failLogger = false
function Helpers.ensureFileLogger()
    return { TraceGeneration = function(stage, details)
        if failLogger then error("test logger unavailable") end
        messages[#messages + 1] = stage .. " " .. details
    end }
end
'@ + "`n" + $traceFunction + @'
Helpers.traceGeneration("wait", "first", "character:1")
Helpers.traceGeneration("wait", "duplicate", "character:1")
assert(#messages == 1)
globalTick = 61
Helpers.traceGeneration("wait", "later", "character:1")
assert(#messages == 2)
Helpers.traceGeneration("release", "ready")
assert(#messages == 3 and messages[3]:find("tick=61 gateActive=true"))
failLogger = true
Helpers.traceGeneration("error", "must not escape")
assert(initialEquipGateActive == true and globalTick == 61)
'@
$null = $script.DoString($luaChecks)
Write-Output 'PASS: client Lua parses; repeated waits are throttled, release is retained, logger errors do not alter gate state.'

# Exercise the Lua bridge setup and logging against the registered facade name.
$bridgeStart = $clientSource.IndexOf('function Helpers.createWardrobeApi()')
$bridgeEnd = $clientSource.IndexOf('function Helpers.log(', $bridgeStart)
$bridgeFunctions = $clientSource.Substring($bridgeStart, $bridgeEnd - $bridgeStart)
$bridgeChecks = @'
local Helpers = {}
local EXPECTED_CSHARP_VERSION = "test-version"
local requestedType, loggedLevel, loggedMessage
local api = {
    GetVersion = function() return "test-version" end,
    Write = function(level, message)
        loggedLevel, loggedMessage = level, message
        return true
    end
}
local LuaUserData = { CreateStatic = function(name)
    requestedType = name
    return api
end }
'@ + "`n" + $bridgeFunctions + @'
assert(Helpers.createWardrobeApi() == api)
assert(requestedType == "BaroWardrobeSwitcher.WAPI")
assert(Helpers.writeLog("DEBUG", "bridge check"))
assert(loggedLevel == "DEBUG" and loggedMessage == "bridge check")
api.Write = function() error("unavailable log") end
assert(Helpers.writeLog("INFO", "failure") == false)
api.GetVersion = function() return "old-version" end
Helpers.fileLogger = nil
local rejected, reason = Helpers.createWardrobeApi()
assert(rejected == nil and reason:find("version mismatch"))
assert(Helpers.writeLog("INFO", "missing bridge") == false)
LuaUserData.CreateStatic = function() error("not registered") end
rejected, reason = Helpers.createWardrobeApi()
assert(rejected == nil and reason:find("not registered"))
'@
$null = $script.DoString($bridgeChecks)

$apiSource = Get-Content (Join-Path $modRoot 'CSharp/Client/WAPI.cs') -Raw
$apiMethods = [regex]::Matches($apiSource, 'public static \w+ (\w+)\(') |
    ForEach-Object { $_.Groups[1].Value }
$bridgeCalls = [regex]::Matches($clientSource,
    '\b(?:VisualOverride|WardrobePersistence|override|bridge|persistence|logger)\.(\w+)\(') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($method in $bridgeCalls) {
    if ($method -notin $apiMethods) { throw "Lua calls missing WAPI method: $method" }
}
Write-Output 'PASS: WAPI name, version rejection, log forwarding/failure handling, and all Lua bridge method names.'
