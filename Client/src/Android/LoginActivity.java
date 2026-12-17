package vn.trankyloan.the.offline.nativeui;

import android.content.Intent;
import android.os.Bundle;
import android.os.SystemClock;
import android.util.Log;
import android.view.View;
import java.io.IOException;
import java.io.InputStream;
import java.util.Enumeration;
import java.util.zip.CRC32;
import java.util.zip.ZipEntry;
import java.util.zip.ZipFile;
import org.cocos2dx.lib.Cocos2dxActivity;

public final class LoginActivity extends Cocos2dxActivity {
    static { LocalServer.contentRevision = DevEndpoint.CONTENT; }
    private static final LocalServer server = new LocalServer();
    private static ClientUpdates updates;
    private static String apkPath;
    private static String catalogDirectory;

    // Correlate task reuse and Cocos startup with logcat without recording
    // intent extras, saved state contents or any player/session identifiers.
    private void traceLifecycle(String event) {
        Log.i("TranKyOffline", "DevLifecycle " + event
            + " pid=" + android.os.Process.myPid()
            + " task=" + getTaskId() + " instance=" + System.identityHashCode(this)
            + " elapsedMs=" + SystemClock.elapsedRealtime()
            + " finishing=" + isFinishing() + " changingConfig=" + isChangingConfigurations());
    }

    @Override
    protected void onCreate(Bundle state) {
        traceLifecycle("create restored=" + (state != null));
        server.deviceStore(new DeviceSessionStore(getApplicationContext()));
        if (updates==null) updates=new ClientUpdates(getApplicationContext());
        apkPath = getPackageCodePath();
        java.io.File external = getExternalFilesDir(null);
        if (external != null) catalogDirectory = external.getAbsolutePath() + "/";
        System.loadLibrary("new_sdk");
        System.loadLibrary("cocos2dlua");
        Log.i("TranKyOffline", "Cocos native libraries loaded");
        super.onCreate(state);
        getWindow().getDecorView().setSystemUiVisibility(
            View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_FULLSCREEN
            | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
            | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
    }

    @Override
    public void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        traceLifecycle("newIntent");
    }

    @Override
    public void onResume() {
        super.onResume();
        traceLifecycle("resume");
    }

    @Override
    public void onPause() {
        traceLifecycle("pause");
        super.onPause();
    }

    @Override
    public void onDestroy() {
        traceLifecycle("destroy");
        super.onDestroy();
    }

    public static void log(String message) {
        Log.i("TranKyOffline", message);
    }

    public static String developmentRoot() {
        return "";
    }

    public static boolean beginDataUpdate() { return updates.start(); }
    public static String dataUpdateStatus() { return updates.status(); }

    public static String catalogDirectory() { return catalogDirectory; }
    public static boolean beginLevelCheck(String hero) { return server.levelCheck(hero); }
    public static String levelCheck() { return server.levelResult(); }
    public static boolean beginLevelUp(String hero, String mode, String revision, String config, int costIndex) {
        return server.levelUp(hero,mode,revision,config,costIndex);
    }
    public static boolean beginRefinementRead(String item) { return server.readRefinement(item); }
    public static String refinementQuote() { return server.refinementResult(); }
    public static boolean beginRefine(String item, String itemRevision, int steps, int material, int count,
                                      String revision, String config) {
        return server.refine(item,itemRevision,steps,material,count,revision,config);
    }
    public static boolean beginReinforcementRead(String item) { return server.readReinforcement(item); }
    public static String reinforcementQuote() { return server.reinforcementResult(); }
    public static boolean beginReinforce(String item, String itemRevision, String mode, String revision, String config) {
        return server.reinforce(item,itemRevision,mode,revision,config);
    }
    public static boolean beginShopMaterialsRead(String hero) { return server.readShopMaterials(hero); }
    public static String shopMaterials() { return server.shopMaterials(); }

    public static boolean beginEvolutionRead(String hero) { return server.readEvolution(hero); }
    public static String evolutionQuote() { return server.evolutionResult(); }
    public static boolean beginEvolveHero(String hero, int rule, String revision, String config) {
        return server.evolveHero(hero,rule,revision,config);
    }
    public static boolean beginGrowthRead() { return server.readGrowth(); }
    public static boolean beginCampaignRead() { return server.readCampaign(); }
    public static boolean beginCampaignDeployment(int stageId) { return server.readCampaignDeployment(stageId); }
    public static boolean beginRecruitmentRead() { return server.readRecruitment(); }
    public static String takeRecruitment() { return server.takeRecruitment(); }
    public static boolean beginCampaignClaim(int chapters, String revision, String claimRevision) {
        return server.claimCampaign(chapters,revision,claimRevision);
    }
    public static String campaignProgress() { return server.campaignProgress(); }
    public static String campaignDeployment() { return server.campaignDeployment(); }
    public static String growthRewards() { return server.growthResult(); }
    public static boolean beginGrowthClaim(int tier, String revision, String config) {
        return server.claimGrowth(tier,revision,config);
    }

    public static boolean beginAuthentication(String username, String password, boolean register) {
        return server.authenticate(username, password, register);
    }

    public static String pollAuthentication() {
        return server.poll();
    }

    public static boolean beginResumeSession() { return server.resumeSession(); }
    public static void cancelResumeSession() { server.cancelResume(); }

    public static void signOut() {
        server.signOut();
    }

    public static String character(int serverId) {
        return server.profile();
    }

    public static boolean beginProfileRead() {
        return server.refresh();
    }

    public static boolean beginCreateCharacter(int template, String name) {
        return server.create(template, name);
    }

    public static boolean beginSetFormation(int slot, String revision) {
        return server.formation(slot, revision);
    }

    public static boolean beginFormationRead() {
        return server.refreshFormation();
    }

    public static String formationBoard() {
        return server.formationBoard();
    }

    public static boolean beginArrange(String heroes, String revision, String schedule) {
        return server.arrange(heroes,revision,schedule);
    }

    public static boolean beginPlaceHero(int slot, String heroId, String revision, String expectedHero) {
        return server.placeHero(slot, heroId, revision, expectedHero);
    }

    public static boolean beginSwapHeroes(int first, int second, String firstHero, String secondHero, String revision) {
        return server.swapHeroes(first, second, firstHero, secondHero, revision);
    }

    public static boolean beginRosterRead() {
        return server.refreshRoster();
    }

    public static boolean beginRenameCharacter(String name) {
        return server.rename(name);
    }

    public static String roster() {
        return server.roster();
    }

    public static boolean beginBagRead() {
        return server.refreshBag(false);
    }

    public static boolean beginStaminaRead() {
        return server.refreshBag(true);
    }

    public static boolean beginAssetsRead() { return server.readAssets(); }
    public static String ownedAssets() { return server.ownedAssets(); }
    public static boolean beginExpandBag(String bag, int purchases, String revision, String policy) {
        return server.expandBag(bag,purchases,revision,policy);
    }
    public static boolean beginCompose(int template, int count, String revision, String config) {
        return server.compose(template,count,revision,config);
    }
    public static boolean beginSellItems(String stacks, String revision, String config) {
        return server.sellItems(stacks,revision,config);
    }
    public static boolean beginOpenBoxes(String stacks, String revision, String config) {
        return server.openBoxes(stacks,revision,config);
    }
    public static boolean beginUseDirect(int template, int count, String revision, String config) {
        return server.useDirect(template,count,revision,config);
    }
    public static boolean beginUseChoice(int template, int count, int index, String revision, String config) {
        return server.useChoice(template,count,index,revision,config);
    }
    public static boolean beginUseLot(int template, int count, int index, String revision, String config, String lot) {
        return lot!=null && server.useLot(template,count,index,revision,config,lot);
    }
    public static boolean beginChangeEquipment(int slot, String hero, String item, String revision, String itemRevision, int equip) {
        return server.changeEquipment(slot,hero,item,revision,itemRevision,equip,0,"","");
    }
    public static boolean beginMoveEquipment(int slot, String hero, String item, String revision, String itemRevision,
                                             int fromSlot, String replaceId, String replaceRevision) {
        return server.changeEquipment(slot,hero,item,revision,itemRevision,1,fromSlot,replaceId,replaceRevision);
    }
    public static boolean beginRemoveHero(int slot, String hero, String revision) {
        return server.removeHero(slot,hero,revision);
    }

    public static String itemBag() {
        return server.itemBag();
    }

    public static boolean beginFashionCost(int fashionId) { return server.readFashionCost(fashionId); }
    public static String fashionQuote() { return server.fashionQuote(); }
    public static boolean beginFashionStrength(int fashionId, int level, String revision, String config) {
        return server.strengthenFashion(fashionId,level,revision,config);
    }

    public static boolean beginBookChange(int page, int target, int fashion, int source, String revision, String catalog) {
        return server.changeBook(page,target,fashion,source,revision,catalog);
    }

    public static boolean beginSetFashionVisual(int fashionId, String revision) {
        return server.setFashionVisual(fashionId, revision);
    }

    public static boolean beginSetHeadFrame(int frameId) {
        return server.setFrame(frameId);
    }

    public static int checkBundledAssets() {
        int checked = 0;
        byte[] buffer = new byte[32768];
        try (ZipFile packageFile = new ZipFile(apkPath)) {
            for (Enumeration<? extends ZipEntry> files = packageFile.entries(); files.hasMoreElements();) {
                ZipEntry entry = files.nextElement();
                if (entry.isDirectory() || !entry.getName().startsWith("assets/")) {
                    continue;
                }
                CRC32 crc = new CRC32();
                try (InputStream data = packageFile.getInputStream(entry)) {
                    int length;
                    while ((length = data.read(buffer)) != -1) {
                        crc.update(buffer, 0, length);
                    }
                }
                if (crc.getValue() != entry.getCrc()) {
                    Log.w("TranKyOffline", "Asset CRC mismatch: " + entry.getName());
                    return -1;
                }
                checked++;
            }
        } catch (IOException failure) {
            Log.w("TranKyOffline", "Asset verification failed", failure);
            return -1;
        }
        Log.i("TranKyOffline", "Verified bundled asset CRCs: " + checked);
        return checked;
    }
}
