using System.IO.Compression;

namespace TranKyLoanThe.GameServer.Host;

// Serve only signed metadata and content-addressed payloads, never arbitrary
// project paths. A publisher can atomically replace the archive between reads.
internal static class ClientUpdateRoutes
{
    public static void MapClientUpdates(this WebApplication app)
    {
        if (app.Configuration["ClientUpdates:Bundle"] is not {Length:>0} path) return;
        var bundle=Path.GetFullPath(path,app.Environment.ContentRootPath);
        var api=app.MapGroup("/api/local-dev/v1/updates");
        api.MapGet("/manifest",(HttpContext ctx)=>Send(ctx,bundle,"manifest",0));
        api.MapGet("/file",(HttpContext ctx,string hash,long offset)=>
        {
            if (hash.Length!=64 || hash.Any(c=>!char.IsAsciiHexDigitLower(c)) || offset<0)
            {
                ctx.Response.StatusCode=400;
                return Task.CompletedTask;
            }
            return Send(ctx,bundle,"data/"+hash,offset);
        });
    }

    private static async Task Send(HttpContext ctx,string path,string key,long offset)
    {
        var response=ctx.Response;
        response.Headers.CacheControl="no-store";
        try
        {
            await using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            using var archive=new ZipArchive(input,ZipArchiveMode.Read);
            if (archive.GetEntry(key) is not { } entry) { response.StatusCode=404; return; }
            if (entry.Length<=0 || entry.Length>(key=="manifest"?2L<<20:128L<<20) || offset>=entry.Length)
            { response.StatusCode=416; return; }
            await using var payload=entry.Open();
            if (offset>0)
            {
                byte[] buffer=new byte[65536];
                long left=offset;
                while (left>0)
                {
                    int n=await payload.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,left)),ctx.RequestAborted);
                    if (n==0) throw new InvalidDataException();
                    left-=n;
                }
                response.StatusCode=206;
                response.Headers.ContentRange=$"bytes {offset}-{entry.Length-1}/{entry.Length}";
            }
            response.ContentType=key=="manifest"?"application/json":"application/octet-stream";
            response.ContentLength=entry.Length-offset;
            await payload.CopyToAsync(response.Body,ctx.RequestAborted);
        }
        catch (Exception ex) when (!response.HasStarted && ex is IOException or InvalidDataException)
        {
            response.StatusCode=503;
        }
    }
}
