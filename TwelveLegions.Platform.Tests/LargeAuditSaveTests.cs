using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;
namespace TwelveLegions.Platform.Tests;
[Collection("Platform environment")]
public sealed class LargeAuditSaveTests(ITestOutputHelper output)
{
    private static readonly Type Store = typeof(L12PlatformStore);
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    private static object State(L12PlatformStore s) => Store.GetProperty("_data", Instance)!.GetValue(s)!;
    [Theory]
    [InlineData(1024, false)]
    [InlineData(4096, false)]
    [InlineData(262144, false)]
    [InlineData(262144, true)]
    [InlineData(4194304, false)]
    public void ProfileMergeRollbackAndRealSettings(int size, bool random)
    {
        if (Environment.GetEnvironmentVariable("L12_TEST_LARGE_AUDIT_PROFILE") != "1") return;
        using var f = new RankedIdentityFixture();
        var store=f.Store;
        var data=State(store);
        var commands=(IList)data.GetType().GetProperty("AdminCommands")!.GetValue(data)!;
        var type=commands.GetType().GetGenericArguments()[0];
        for(var i=0;i<145;i++){
            var row=Activator.CreateInstance(type,true)!;
            type.GetProperty("PayloadJson")!.SetValue(row,JsonSerializer.Serialize(new string('a',32768)));
            commands.Add(row);
        }
        Store.GetMethod("Save",Instance)!.Invoke(store,[true]);
        string payload;
        if(random){var bytes=new byte[size/2];new Random(9027).NextBytes(bytes);payload=Convert.ToHexString(bytes);}
        else payload=new string('x',size);
        var count=size>=4194304?4:16;
        for(var i=0;i<count;i++)store.RecordAdminRead(f.Admin,L12Permission.AdminAnalyticsRead,"analytics","read-card-list",payload+i,new("large-audit","admin.analytics.read"));
        void Settings(int i)=>store.ApplyAudioPreferences(f.Admin.Id,new(SfxVolume:i%2==0?0.3:0.4));
        Settings(0);Settings(1);
        Assert.True(store.LastSavePatchedCore && store.LastSaveReusedHistory);
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=store.TransactionalStoragePath,Pooling=false}.ToString());db.Open();
        using (var diag=db.CreateCommand()) {
            diag.CommandText="SELECT payload_json FROM admin_audit_events ORDER BY length(payload_json) DESC LIMIT 1";
            var body=(string)diag.ExecuteScalar()!;
            using var packed=new MemoryStream();
            using(var zip=new System.IO.Compression.GZipStream(packed,System.IO.Compression.CompressionLevel.Fastest,true))zip.Write(System.Text.Encoding.UTF8.GetBytes(body));
            output.WriteLine($"AUDIT_DIAG size={size} chars={body.Length} compressed={packed.Length} reused={store.LastAuditReusedRows}");
        }
        var merge=Store.GetMethod("MergeIndependentAudit",Static)!;
        var root=(byte[])Store.GetField("_lastCommittedSnapshot",Instance)!.GetValue(store)!;
        root=(byte[])Store.GetMethod("HistoryBase",Static)!.Invoke(null,[root])!;
        var table=Store.GetField("RollbackHistory",Static)!.GetValue(null)!;
        object?[] find=[root,null];
        Assert.True((bool)table.GetType().GetMethod("TryGetValue")!.Invoke(table,find)!);
        var anchor=find[1]!;
        object Property(object o,string n)=>o.GetType().GetProperty(n)!.GetValue(o)!;
        var check=Activator.CreateInstance(Store.GetNestedType("HistoryCheck",BindingFlags.NonPublic)!,
            BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[anchor,null],null)!;
        var prepare=Store.GetMethod("PreparePartitionedRollback",Instance)!;
        var stages=new[]{"merge","rollback","settings"};
        foreach(var stage in stages){
            var samples=new List<(double Ms,long Bytes)>();
            for(var i=0;i<12;i++){
                using var tx=stage=="merge"?db.BeginTransaction():null;
                var before=GC.GetAllocatedBytesForCurrentThread();var at=Stopwatch.GetTimestamp();
                if(stage=="merge")merge.Invoke(null,[db,State(store),tx,true]);
                else if(stage=="rollback"){
                    object?[] args=[State(store),Property(anchor,"CoreHash"),check,Property(anchor,"CoreBytes"),Property(Property(anchor,"Proof"),"Capacity"),false,default(ReadOnlyMemory<byte>),null];
                    prepare.Invoke(store,args);Assert.True((bool)args[5]!);
                } else Settings(i);
                var ms=Stopwatch.GetElapsedTime(at).TotalMilliseconds;var bytes=GC.GetAllocatedBytesForCurrentThread()-before;
                if(i>=4)samples.Add((ms,bytes));
            }
            var ordered=samples.OrderBy(x=>x.Ms).ToArray();
            output.WriteLine($"LARGE_AUDIT size={size} random={random} rows={count} stage={stage} ms={ordered[3].Ms:F3} p95={ordered[7].Ms:F3} bytes={samples.Select(x=>x.Bytes).Order().ElementAt(3)}");
        }
        Assert.True(store.LastSavePatchedCore && store.LastSaveReusedHistory);
    }
}
