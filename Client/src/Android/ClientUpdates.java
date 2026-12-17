package vn.trankyloan.the.offline.nativeui;

import android.content.Context;
import android.content.SharedPreferences;
import android.system.Os;
import android.util.Base64;
import android.util.Log;
import java.io.*;
import java.net.HttpURLConnection;
import java.net.Proxy;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.security.spec.X509EncodedKeySpec;
import java.util.*;
import org.json.*;

// Startup barrier for signed, cumulative data overlays. A release sequence is
// scoped to one exact bootstrap. No APK, DEX, native library or DB is accepted.
final class ClientUpdates {
    private static final String API=DevEndpoint.URL+"/api/local-dev/v1/updates/";
    private static final String PATH="scripts/[A-Za-z0-9_-]+\\.lua|res/(?:[A-Za-z0-9_-]+/)*[A-Za-z0-9_-][A-Za-z0-9_.-]*\\.(?:png|jpg|plist|ccz|pb|json|atlas|mp3|ogg|fnt|ttf|xmlb|plistb)";
    private final Context app;
    private final File root;
    private final SharedPreferences prefs;
    private volatile String state="idle";
    private volatile String active="";
    private volatile long done,total;

    ClientUpdates(Context app) {
        this.app=app;
        root=new File(app.getFilesDir(),"client-updates");
        prefs=app.getSharedPreferences("client-updates",Context.MODE_PRIVATE);
    }

    synchronized boolean start() {
        if ("checking".equals(state) || "downloading".equals(state)) return false;
        done=total=0;
        active="";
        state="checking";
        new Thread(() -> {
            try {
                apply();
                Log.i("TranKyOffline","Data update verified bytes="+done+" required="+total);
                state="ready";
            } catch (Exception error) {
                Log.w("TranKyOffline","Data update rejected: "+error.getClass().getSimpleName());
                state=error instanceof GeneralSecurityException ? "invalid" : "retry";
            }
        },"client-data").start();
        return true;
    }
    String status() { return state+"|"+done+"|"+total+"|"+active; }

    private static byte[] read(InputStream input,int limit) throws IOException {
        try (InputStream in=input; ByteArrayOutputStream out=new ByteArrayOutputStream()) {
            byte[] buf=new byte[8192];
            for (int n;(n=in.read(buf))!=-1;) {
                if (out.size()+n>limit) throw new IOException();
                out.write(buf,0,n);
            }
            return out.toByteArray();
        }
    }
    private static HttpURLConnection open(String path) throws IOException {
        HttpURLConnection c=(HttpURLConnection)new URL(API+path).openConnection(Proxy.NO_PROXY);
        c.setInstanceFollowRedirects(false);
        c.setConnectTimeout(4000);
        c.setReadTimeout(12000);
        c.setUseCaches(false);
        c.setRequestProperty("Accept-Encoding","identity");
        return c;
    }
    private static String hex(byte[] bytes) {
        StringBuilder result=new StringBuilder();
        for (byte b:bytes) result.append(String.format(Locale.ROOT,"%02x",b&255));
        return result.toString();
    }
    private static boolean matches(File file,long length,String sha) throws Exception {
        if (!file.isFile() || file.length()!=length) return false;
        MessageDigest digest=MessageDigest.getInstance("SHA-256");
        try (InputStream in=new FileInputStream(file)) {
            byte[] buf=new byte[65536];
            for (int n;(n=in.read(buf))!=-1;) digest.update(buf,0,n);
        }
        return hex(digest.digest()).equals(sha);
    }
    private static void check(boolean ok) throws GeneralSecurityException {
        if (!ok) throw new GeneralSecurityException();
    }
    private static void remove(File file) throws IOException {
        if (!file.exists()) return;
        File[] children=file.listFiles();
        if (children!=null) for (File child:children) remove(child);
        if (!file.delete()) throw new IOException();
    }
    private static void mkdir(File dir) throws IOException {
        if (!dir.isDirectory() && !dir.mkdirs()) throw new IOException();
    }
    private static final class Part {
        final String path,sha;
        final long size;
        Part(JSONObject row) throws Exception {
            path=row.getString("path"); sha=row.getString("sha256"); size=row.getLong("size");
            check(path.length()<=220 && path.matches(PATH) && !path.equals("scripts/main.lua")
                && !path.equals("scripts/bootstrap.lua") && sha.matches("[a-f0-9]{64}")
                && size>0 && size<=128L*1024*1024);
        }
    }
    private void apply() throws Exception {
        String base=new String(read(app.getAssets().open("update-base.txt"),64),StandardCharsets.US_ASCII);
        check(base.matches("[a-f0-9]{64}"));
        HttpURLConnection c=open("manifest");
        JSONObject env;
        try {
            if (c.getResponseCode()!=200) throw new IOException();
            env=new JSONObject(new String(read(c.getInputStream(),2097152),StandardCharsets.UTF_8));
        } finally { c.disconnect(); }
        byte[] raw=Base64.decode(env.getString("payload"),Base64.NO_WRAP);
        byte[] key=read(app.getAssets().open("update-public.der"),1024);
        Signature sig=Signature.getInstance("SHA256withRSA");
        sig.initVerify(KeyFactory.getInstance("RSA").generatePublic(new X509EncodedKeySpec(key)));
        sig.update(raw);
        check(sig.verify(Base64.decode(env.getString("signature"),Base64.NO_WRAP)));
        String id=hex(MessageDigest.getInstance("SHA-256").digest(raw));
        JSONObject data=new JSONObject(new String(raw,StandardCharsets.UTF_8));
        int seq=data.getInt("sequence");
        int previous=prefs.getInt(base+".seq",0);
        String last=prefs.getString(base+".id","");
        check(seq>=1 && data.getInt("format")==1 && base.equals(data.getString("base"))
            && (seq>previous || (seq==previous && id.equals(last))));
        JSONArray rows=data.getJSONArray("files");
        check(rows.length()<=4096);
        Set<String> paths=new HashSet<>();
        List<Part> parts=new ArrayList<>();
        long bytes=0;
        for (int i=0;i<rows.length();i++) {
            Part part=new Part(rows.getJSONObject(i));
            check(paths.add(part.path.toLowerCase(Locale.ROOT)));
            parts.add(part); bytes+=part.size;
        }
        check(bytes==data.getLong("bytes") && bytes<=512L*1024*1024);
        mkdir(root);
        File live=new File(root,"rev-"+id);
        File old=last.matches("[a-f0-9]{64}")?new File(root,"rev-"+last):null;
        File stage=new File(root,"tmp-"+id);
        File[] dirs=root.listFiles();
        if (dirs!=null) for (File dir:dirs)
            if (!dir.equals(old) && !dir.equals(stage) && !dir.equals(live)
                && dir.getName().matches("(rev|tmp)-[a-f0-9]{64}")) remove(dir);
        boolean complete=live.isDirectory();
        if (complete) for (Part p:parts)
            if (!matches(new File(live,p.path),p.size,p.sha)) { complete=false; break; }
        if (!complete) {
            mkdir(stage);
            List<Part> missing=new ArrayList<>();
            for (Part p:parts) {
                File target=new File(stage,p.path);
                mkdir(target.getParentFile());
                if (matches(target,p.size,p.sha)) continue;
                remove(target);
                if (old!=null) {
                    File source=new File(old,p.path);
                    if (matches(source,p.size,p.sha)) {
                        Os.link(source.getPath(),target.getPath());
                        continue;
                    }
                }
                File partial=new File(stage,p.path+".part");
                if (partial.length()>=p.size) remove(partial);
                total+=p.size-partial.length();
                missing.add(p);
            }
            if (stage.getUsableSpace()<total+4194304L) throw new IOException();
            if (total>0) state="downloading";
            for (Part p:missing) download(p,stage);
            check(done==total);
            if (live.exists()) remove(live); // only a failed integrity check reaches here
            if (!stage.renameTo(live)) throw new IOException();
        }
        if (!prefs.edit().putInt(base+".seq",seq).putString(base+".id",id).commit())
            throw new IOException();
        active=parts.isEmpty()?"":live.getAbsolutePath();
        if (old!=null && !live.equals(old)) remove(old);
        if (stage.exists()) remove(stage);
    }

    private void download(Part p,File stage) throws Exception {
        File partial=new File(stage,p.path+".part");
        long offset=partial.length();
        HttpURLConnection c=open("file?hash="+p.sha+"&offset="+offset);
        try {
            if (c.getResponseCode()!=(offset>0?206:200) || c.getContentLengthLong()!=p.size-offset)
                throw new IOException();
            if (offset>0 && !("bytes "+offset+"-"+(p.size-1)+"/"+p.size).equals(c.getHeaderField("Content-Range")))
                throw new IOException();
            try (InputStream in=c.getInputStream(); FileOutputStream out=new FileOutputStream(partial,offset>0)) {
                byte[] buf=new byte[65536];
                long count=offset;
                for (int n;(n=in.read(buf))!=-1;) {
                    count+=n;
                    if (count>p.size) throw new IOException();
                    out.write(buf,0,n);
                    done+=n;
                }
                out.getFD().sync();
                if (count!=p.size) throw new IOException();
            }
        } finally { c.disconnect(); }
        if (!matches(partial,p.size,p.sha)) { remove(partial); throw new GeneralSecurityException(); }
        if (!partial.renameTo(new File(stage,p.path))) throw new IOException();
    }
}
