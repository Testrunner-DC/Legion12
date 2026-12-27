using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
namespace TwelveLegions.Platform.Tests;
[Collection("Platform environment")]
public sealed class CompressedAuditImageTests
{
    private static readonly Type Store=typeof(L12PlatformStore);
    private const BindingFlags Static=BindingFlags.Static|BindingFlags.NonPublic;
    private const string Columns="id,created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256";
    private static readonly JsonSerializerOptions Options=(JsonSerializerOptions)Store.GetField("PlatformSnapshotJsonOptions",Static)!.GetValue(null)!;
    [Theory]
    [InlineData("UTF-8","payload")]
    [InlineData("UTF-8","hash")]
    [InlineData("UTF-8","both")]
    [InlineData("UTF-8","null-empty")]
    [InlineData("UTF-8","offset")]
    [InlineData("UTF-16le","payload")]
    [InlineData("UTF-16le","hash")]
    [InlineData("UTF-16le","both")]
    [InlineData("UTF-16le","null-empty")]
    [InlineData("UTF-16le","offset")]
    public void WarmLargeImagesStillRejectEveryStoredChange(string encoding,string change)
    {
        using var f=new Fixture(encoding);
        f.Merge();
        var row=f.Rows[0]!;
        if(encoding=="UTF-8")Assert.True(f.Matches(row));
        switch(change){
            case "payload":f.Execute("UPDATE admin_audit_events SET payload_json=payload_json||' ';");break;
            case "hash":f.Execute("UPDATE admin_audit_events SET payload_sha256='bad';");break;
            case "both":f.Change("Target",new string('z',8192));break;
            case "null-empty":f.Change("CommandId","", "command_id=''");break;
            case "offset":f.Change("CreatedAt",new DateTimeOffset(2026,1,1,8,0,0,TimeSpan.FromHours(8)),"created_utc='2026-01-01T08:00:00.0000000+08:00'");break;
        }
        Assert.False(f.Matches(row));
        var e=Assert.Throws<TargetInvocationException>(()=>f.Merge());
        Assert.IsType<InvalidDataException>(e.InnerException);
    }

    [Theory]
    [InlineData("UTF-8")]
    [InlineData("UTF-16le")]
    public void NoncanonicalJsonIsFullyValidatedAndWarmImagesPreserveItsBytes(string encoding)
    {
        using var f=new Fixture(encoding);
        f.Merge();
        f.ReplacePayload(" \n"+f.Payload+"\n ");
        f.Merge();
        if(encoding=="UTF-8")Assert.True(f.Matches(f.Rows[0]!));
        f.Execute("UPDATE admin_audit_events SET payload_sha256='changed';");
        Assert.False(f.Matches(f.Rows[0]!));
        Assert.IsType<InvalidDataException>(Assert.Throws<TargetInvocationException>(()=>f.Merge()).InnerException);
    }

    [Theory]
    [InlineData("magic")]
    [InlineData("middle")]
    [InlineData("tail")]
    [InlineData("truncated")]
    public void CorruptedCompressedMemoryFallsBackToFullStoredValidation(string mode)
    {
        using var f=new Fixture("UTF-8");f.Merge();
        var row=f.Rows[0]!;var image=f.Image(row);
                var imageField=image.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic)
            .Single(x=>x.FieldType==typeof(byte[]) && x.Name!="_imageDigest");
        var bytes=(byte[])imageField.GetValue(image)!;
                Assert.True(bytes.Length>10);
        if(mode=="truncated")imageField.SetValue(image,bytes[..^4]);
        else bytes[mode=="magic"?0:mode=="tail"?bytes.Length-1:bytes.Length/2]^=0xff;
        Assert.False(f.Matches(row));
        f.Merge(); // The untouched SQL ledger remains authoritative and passes the full validator.
        Assert.True(f.Matches(f.Rows[0]!));
    }

    [Fact]
    public void ProcessBudgetIsBoundedAndOverBudgetRowsRemainVerifiable()
    {
        using var f=new RankedIdentityFixture();
        var data=new byte[32768];new Random(2718).NextBytes(data);var body=Convert.ToHexString(data);
        for(var i=0;i<300;i++)f.Store.RecordAdminRead(f.Admin,L12Permission.AdminAnalyticsRead,"analytics","read-card-list",body+i,new("budget","admin.analytics.read"));
        f.Store.ApplyResponsePreference(f.Admin.Id,L12GameEngine.ValidOnlyResponseMode,"budget-first");
        f.Store.ApplyResponsePreference(f.Admin.Id,L12GameEngine.DefaultResponseMode,"budget-repeat");
        var used=(int)Store.GetField("_compressedAuditImageBytes",Static)!.GetValue(null)!;
        Assert.InRange(used,0,8*1024*1024);
        Assert.True(f.Store.LastAuditReusedRows<300);
        Assert.True(f.Store.LastAuditAppend.Compared>=300);
    }

    [Theory]
    [InlineData(4096)]
    [InlineData(4194304)]
    public void CompressibleLargeRowsWarmWithoutChangingStoredContent(int size)
    {
        using var f=new Fixture("UTF-8",size);f.Merge();
        Assert.True(f.Matches(f.Rows[0]!));
        f.Merge();Assert.True(f.Matches(f.Rows[0]!));
    }
    [Fact]
    public void IncompressibleRowsKeepFullValidationOnEveryMerge()
    {
        using var f=new Fixture("UTF-8",131072,true);f.Merge();f.Merge();
        var rejected=Store.GetField("IncompressibleAuditImages",Static)!.GetValue(null)!;
        object?[] lookup=[f.Rows[0],null];
        Assert.True((bool)rejected.GetType().GetMethod("TryGetValue")!.Invoke(rejected,lookup)!);
        f.Execute("UPDATE admin_audit_events SET payload_sha256='bad';");
        Assert.IsType<InvalidDataException>(Assert.Throws<TargetInvocationException>(()=>f.Merge()).InnerException);
    }
    [Fact]
    public void BlobPayloadNeverBorrowsTextImageProof()
    {
        using var f=new Fixture("UTF-8");f.Merge();var row=f.Rows[0]!;
        f.Execute("UPDATE admin_audit_events SET payload_json=CAST(payload_json AS BLOB);");
        Assert.False(f.Matches(row));f.Merge();
        f.Execute("UPDATE admin_audit_events SET payload_sha256='bad';");
        Assert.IsType<InvalidDataException>(Assert.Throws<TargetInvocationException>(()=>f.Merge()).InnerException);
    }
    [Fact]
    public void WeakRowsKeepTheirReservationAliveAndReturnItAfterCollection()
    {
        var released=CreateWeakImage();
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();GC.WaitForPendingFinalizers();
        Assert.False(released.Row.IsAlive);Assert.False(released.Lease.IsAlive);
        Assert.InRange((int)Store.GetField("_compressedAuditImageBytes",Static)!.GetValue(null)!,0,released.Before);
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (WeakReference Row,WeakReference Lease,int Before) CreateWeakImage()
    {
        using var f=new Fixture("UTF-8");
        var before=(int)Store.GetField("_compressedAuditImageBytes",Static)!.GetValue(null)!;
        f.Merge();var row=f.Rows[0]!;var image=f.Image(row);
        var lease=image.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic)
            .Single(x=>x.FieldType.Name=="AuditImageReservation").GetValue(image)!;
        var owned=(int)lease.GetType().GetField("_bytes",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(lease)!;
        Assert.True(owned>0);GC.Collect();GC.WaitForPendingFinalizers();
        Assert.True((int)Store.GetField("_compressedAuditImageBytes",Static)!.GetValue(null)!>=owned);
        GC.KeepAlive(f);GC.KeepAlive(image);GC.KeepAlive(lease);
        return (new(row),new(lease),before);
    }

    private sealed class Fixture:IDisposable
    {
        internal readonly SqliteConnection Db=new("Data Source=:memory:");
        private readonly object _data;
        internal IList Rows => (IList)_data.GetType().GetProperty("AdminAudit")!.GetValue(_data)!;
        internal string Payload;
        internal Fixture(string encoding,int asciiTargetSize=-1,bool random=false){
            GC.Collect();GC.WaitForPendingFinalizers();
            Db.Open();Execute($"PRAGMA encoding='{encoding}';");
            Store.GetMethod("InitializeStorageSchema",Static)!.Invoke(null,[Db]);
            _data=Activator.CreateInstance(Store.GetNestedType("DataFile",BindingFlags.NonPublic)!,true)!;

            var row=Activator.CreateInstance(Store.GetNestedType("AdminAuditRow",BindingFlags.NonPublic)!,true)!;
            void Set(string k,object? value)=>row.GetType().GetProperty(k)!.SetValue(row,value);
            Set("Id","image");Set("CreatedAt",new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero));
            Set("Category","analytics");Set("Outcome","succeeded");Set("ActorId","fixture");
                        Set("CommandId",null);Set("CorrelationId","");
            string target;
            if(random){var b=new byte[asciiTargetSize/2];new Random(818).NextBytes(b);target=Convert.ToHexString(b);}
            else target=asciiTargetSize<0?new string('界',8192):new string('x',asciiTargetSize);
            Set("Target",target);
            Payload=JsonSerializer.Serialize(row,row.GetType(),Options);Rows.Add(row);
            using var c=Db.CreateCommand();c.CommandText="INSERT INTO admin_audit_events VALUES('image','2026-01-01T00:00:00.0000000+00:00','analytics','succeeded','fixture',NULL,'',$p,$h)";
            c.Parameters.AddWithValue("$p",Payload);c.Parameters.AddWithValue("$h",Hash(Payload));c.ExecuteNonQuery();
        }
        internal void Merge(){using var tx=Db.BeginTransaction();Store.GetMethod("MergeIndependentAudit",Static)!.Invoke(null,[Db,_data,tx,true]);}
        internal object Image(object row){
            var table=Store.GetField("AuditImages",Static)!.GetValue(null)!;
            object?[] args=[row,null];Assert.True((bool)table.GetType().GetMethod("TryGetValue")!.Invoke(table,args)!);return args[1]!;
        }
        internal bool Matches(object row){
            using var c=Db.CreateCommand();c.CommandText="SELECT "+Columns+" FROM admin_audit_events";
            using var r=c.ExecuteReader();Assert.True(r.Read());_ =r.GetString(0);
            return (bool)Image(row).GetType().GetMethod("Matches",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(Image(row),[r,row])!;
        }
        internal void Change(string name,object value,string? metadata=null){
            var row=Rows[0]!;var copy=JsonSerializer.Deserialize(Payload,row.GetType(),Options)!;
            copy.GetType().GetProperty(name)!.SetValue(copy,value);
            ReplacePayload(JsonSerializer.Serialize(copy,copy.GetType(),Options));
            if(metadata is not null)Execute("UPDATE admin_audit_events SET "+metadata);
        }
        internal void ReplacePayload(string value){
            using var c=Db.CreateCommand();c.CommandText="UPDATE admin_audit_events SET payload_json=$p,payload_sha256=$h";
            c.Parameters.AddWithValue("$p",value);c.Parameters.AddWithValue("$h",Hash(value));c.ExecuteNonQuery();
        }
        internal void Execute(string sql){using var c=Db.CreateCommand();c.CommandText=sql;c.ExecuteNonQuery();}
        private static string Hash(string s)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
        public void Dispose()=>Db.Dispose();
    }
}
