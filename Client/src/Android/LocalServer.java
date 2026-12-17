package vn.trankyloan.the.offline.nativeui;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.Proxy;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.UUID;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;

final class LocalServer {
    static String contentRevision = "";
    private static final String PROFILE = "/api/local-dev/v1/profile";
    private static final String FORMATION = "/api/local-dev/v1/formation";
    private static final String ROSTER = "/api/local-dev/v1/roster";
    private static final String INVALID_PROFILE = "{\"status\":\"invalid_session\"}";
    private static final int MAX_RESPONSE = 2 * 1024 * 1024;

    private final ExecutorService worker = Executors.newSingleThreadExecutor(task -> new Thread(task, "local-game-http"));
    private Future<Result> pending;
    private String bearer;
    private String profile;
    private String roster;
    private String formation;
    private String bag;
    private String assets;
    private String level;
    private String evolution;
    private String shopMaterials;
    private static final String FASHION_STRENGTH=PROFILE+"/fashion/strength";
    private String fashionCost;
    private String reinforcement;
    private String refinement;
    private static final String REFINEMENT="/api/local-dev/v1/equipment/refinement";
    private static final String REINFORCEMENT="/api/local-dev/v1/equipment/reinforcement";
    private String growth;
    private String campaign;
    private String campaignDeployment;
    private String recruitment;

    interface DeviceStore {
        String read() throws Exception;
        void save(String token) throws Exception;
        void clear();
    }
    private DeviceStore devices;
    private boolean restoring;
    private long loginEpoch;

    synchronized void deviceStore(DeviceStore store) { devices=store; }

    synchronized boolean resumeSession() {
        if (pending!=null || devices==null) return false;
        final DeviceStore store=devices;
        restoring=true;
        return begin(() -> {
            String device;
            try { device=store.read(); }
            catch (Exception failure) { return new Result("device_unreadable",null,null); }
            if (device==null) return new Result("no_device",null,null);
            try {
                String signed=request("POST","/api/sessions/resume",device,null).getString("token");
                return new Result("signed_in",signed,readProfile(signed));
            } catch (RequestFailure failure) {
                if (!"invalid_session".equals(failure.code)) throw failure;
                return new Result("device_revoked",null,null);
            }
        });
    }

    synchronized void cancelResume() {
        if (!restoring) return;
        if (pending!=null) pending.cancel(true);
        pending=null;
        restoring=false;
    }

    synchronized boolean authenticate(String username, String password, boolean register) {
        final DeviceStore store=devices;
        final long epoch=loginEpoch;
        return begin(() -> {
            JSONObject credentials = new JSONObject().put("username", username).put("password", password);
            if (register) {
                request("POST", "/api/accounts", null, credentials);
                return new Result("registered", null, null);
            }

            JSONObject session = request("POST", store==null ? "/api/sessions" : "/api/sessions/device", null, credentials);
            String signed = session.getString("token");
            try {
                String data = readProfile(signed);
                if (store!=null) {
                    synchronized (this) {
                        if (epoch!=loginEpoch) throw new RequestFailure("login_cancelled");
                        try { store.save(session.getString("deviceToken")); }
                        catch (Exception failure) { throw new RequestFailure("device_storage_error"); }
                    }
                }
                return new Result("signed_in", signed, data);
            } catch (IOException | JSONException | RequestFailure failure) {
                try { request("DELETE", "/api/sessions/current", signed, null); }
                catch (IOException | JSONException | RequestFailure ignored) { }
                throw failure;
            }
        });
    }

    synchronized boolean refresh() {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> new Result("ok", null, readProfile(session)));
    }

    synchronized boolean create(int template, String name) {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> {
            JSONObject result = request("POST", PROFILE, session,
                    new JSONObject().put("templateId", template).put("name", name));
            return new Result("created", null, checkedProfile(result));
        });
    }

    synchronized boolean refreshRoster() {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> new Result("ok", null, null, readRoster(session)));
    }

    synchronized boolean refreshFormation() {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> {
            try {
                JSONObject snapshot = request("GET", FORMATION + "/snapshot", session, null);
                JSONObject current = snapshot.getJSONObject("profile");
                JSONObject board = snapshot.getJSONObject("formation");
                if (current.getLong("revision") != board.getLong("revision")) throw new RequestFailure("stale_profile");
                String config = snapshot.getString("configRevision");
                if (!config.matches("[0-9a-fA-F]{64}") || (!board.isNull("configRevision")
                        && !config.equals(board.getString("configRevision")))) throw new RequestFailure("catalog_changed");
                board.put("configRevision", config);
                return new Result("ok", null, checkedProfile(current),
                        rosterPayload(snapshot.getJSONObject("roster")), formationPayload(board));
            } catch (RequestFailure failure) {
                // V3 hosts have separate endpoints. Retry only for an absent route.
                if (!"route_unavailable".equals(failure.code)) throw failure;
            }
            JSONObject board = request("GET", FORMATION + "/slots", session, null);
            String heroes = readRoster(session);
            JSONObject current = request("GET", PROFILE, session, null);
            if (board.getLong("revision") != current.optLong("revision")) {
                throw new RequestFailure("stale_profile");
            }
            return new Result("ok", null, checkedProfile(current), heroes, formationPayload(board));
        });
    }

    synchronized String formationBoard() {
        return formation;
    }

    synchronized boolean refreshBag(boolean includeExecutionOffer) {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> {
            JSONObject result = request("GET", "/api/local-dev/v1/inventory/bag", session, null);
            if (result.has("revision")) result.put("revision", Long.toString(result.getLong("revision")));
            JSONArray items = result.getJSONArray("items");
            for (int index = 0; index < items.length(); index++) {
                JSONObject item = items.getJSONObject(index);
                item.put("quantity", Long.toString(item.getLong("quantity")));
                if (!item.isNull("lotId")) item.put("lotId", Long.toString(item.getLong("lotId")));
            }
            result.remove("executionOffer");
            if (includeExecutionOffer) {
                try {
                    result.put("executionOffer", request("GET", "/api/local-dev/v1/shop/execution", session, null));
                } catch (RequestFailure failure) {
                    // Old hosts and hosts without a verified shop still have authoritative stock.
                    if (!"route_unavailable".equals(failure.code) && !"shop_unverified".equals(failure.code)) throw failure;
                }
            }
            return new Result("ok", null, null, null, null, result.toString());
        });
    }

    synchronized String itemBag() {
        return bag;
    }

    synchronized String ownedAssets() { return assets; }

    synchronized String levelResult() { return level; }
    synchronized String evolutionResult() { return evolution; }
    synchronized String reinforcementResult() { return reinforcement; }
    synchronized String refinementResult() { return refinement; }

    synchronized boolean readRefinement(String item) {
        String session=bearer;
        if (session==null) return false;
        return begin(() -> {
            JSONObject quote=request("GET",REFINEMENT+"?equipmentId="+Long.parseLong(item),session,null);
            for (String key : new String[]{"equipmentId","equipmentRevision","revision"})
                quote.put(key,Long.toString(quote.getLong(key)));
            Result result=new Result("ok",null,null);
            result.refinement=quote.toString();
            return result;
        });
    }

    synchronized boolean refine(String item, String itemRevision, int steps, int material, int count,
                                String revision, String config) {
        String session=bearer;
        if (session==null || (steps!=0 && steps!=1 && steps!=10) ||
            (steps==0 ? material<1 || count<1 : material!=0 || count!=0)) return false;
        return begin(() -> {
            JSONObject data=new JSONObject().put("equipmentId",Long.parseLong(item))
                .put("equipmentRevision",Long.parseLong(itemRevision)).put("steps",steps)
                .put("revision",Long.parseLong(revision)).put("configRevision",config);
            if (steps==0) data.put("materials",new JSONObject().put(Integer.toString(material),count));
            return mutate(session,REFINEMENT,data);
        });
    }

    synchronized boolean readReinforcement(String item) {
        String session=bearer;
        if (session==null) return false;
        return begin(() -> {
            JSONObject quote=request("GET",REINFORCEMENT+"?equipmentId="+Long.parseLong(item),session,null);
            for (String key : new String[]{"equipmentId","equipmentRevision","revision"})
                quote.put(key,Long.toString(quote.getLong(key)));
            Result result=new Result("ok",null,null);
            result.reinforcement=quote.toString();
            return result;
        });
    }

    synchronized boolean reinforce(String item, String itemRevision, String mode, String revision, String config) {
        String session=bearer;
        if (session==null || !("single".equals(mode) || "multi".equals(mode))) return false;
        return begin(() -> mutate(session,REINFORCEMENT,new JSONObject()
            .put("equipmentId",Long.parseLong(item)).put("equipmentRevision",Long.parseLong(itemRevision))
            .put("mode",mode).put("revision",Long.parseLong(revision)).put("configRevision",config)));
    }

    synchronized String shopMaterials() { return shopMaterials; }

    synchronized boolean readShopMaterials(String hero) {
        String session=bearer, owner=profile;
        if (session==null || owner==null || hero==null || !hero.matches("[1-9][0-9]{0,18}")) return false;
        final long id;
        try { id=Long.parseLong(hero); }
        catch (NumberFormatException badId) { return false; }
        return begin(() -> {
            JSONObject stock=request("GET",ROSTER+"/materials?heroId="+id,session,null);
            JSONObject snapshot=new JSONObject(owner);
            if (!hero.equals(stock.getString("heroId")) ||
                    !snapshot.getString("revision").equals(stock.getString("revision")))
                throw new RequestFailure("stale_profile");
            Result result=new Result("ok",null,null);
            result.shopMaterials=stock.toString();
            return result;
        });
    }

    synchronized boolean readEvolution(String hero) {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> progression(session,hero,true));
    }

    private static Result progression(String session,String hero,boolean evolution)
            throws IOException, JSONException, RequestFailure {
        String query="?heroId="+Long.parseLong(hero);
        String status="ok";
        JSONObject value;
        try {
            value=request("GET",ROSTER+(evolution ? "/evolution" : "/level-check")+query,session,null);
        } catch (RequestFailure failure) {
            boolean missing=evolution ? "evolution_unverified".equals(failure.code)
                : "level_policy_unavailable".equals(failure.code) || "exp_curve_unavailable".equals(failure.code);
            if (!missing) throw failure;
            value=request("GET",ROSTER+"/materials"+query,session,null);
            if (!hero.equals(value.getString("heroId"))) throw new RequestFailure("stale_profile");
            status="materials_only";
        }
        value.put("revision",Long.toString(value.getLong("revision")));
        Result result=new Result(status,null,null);
        if (evolution) result.evolution=value.toString();
        else result.level=value.toString();
        return result;
    }

    synchronized boolean evolveHero(String hero, int rule, String revision, String config) {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> mutate(session, ROSTER + "/evolution",new JSONObject()
            .put("heroId",Long.parseLong(hero)).put("ruleId",rule)
            .put("revision",Long.parseLong(revision)).put("configRevision",config)));
    }
    synchronized String growthResult() { return growth; }
    synchronized String campaignProgress() { return campaign; }
    synchronized String campaignDeployment() { return campaignDeployment; }
    synchronized String takeRecruitment() {
        String snapshot=recruitment;
        recruitment=null;
        return snapshot;
    }

    synchronized boolean readRecruitment() {
        String session=bearer;
        if (session==null || pending!=null) return false;
        return begin(() -> {
            JSONObject view=request("GET","/api/local-dev/v1/recruitment",session,null);
            JSONArray pools=view.getJSONArray("pools");
            if (!Boolean.FALSE.equals(view.get("drawSupported")) || pools.length()!=2
                    || !view.getString("configRevision").matches("[0-9a-f]{64}"))
                throw new RequestFailure("recruitment_unverified");
            view.put("revision",Long.toString(view.getLong("revision")));
            for (int i=0;i<pools.length();i++) {
                JSONObject pool=pools.getJSONObject(i);
                if (!pool.isNull("counterRevision"))
                    pool.put("counterRevision",Long.toString(pool.getLong("counterRevision")));
            }
            Result result=new Result("ok",null,null);
            result.recruitment=view.toString();
            return result;
        });
    }
    synchronized boolean claimCampaign(int chapters, String revision, String claimRevision) {
        String session=bearer;
        if (session==null || chapters<=2 || claimRevision==null || claimRevision.length()!=64) return false;
        return begin(() -> mutate(session,"/api/local-dev/v1/campaign/claim",
            new JSONObject().put("chapters",chapters).put("revision",Long.parseLong(revision))
                .put("claimRevision",claimRevision)));
    }
    synchronized boolean readCampaign() {
        String session=bearer;
        if (session==null) return false;
        campaign=null;
        return begin(() -> {
            JSONObject view=request("GET","/api/local-dev/v1/campaign",session,null);
            view.put("revision",Long.toString(view.getLong("revision")));
            Result result=new Result("ok",null,null);
            result.campaign=view.toString();
            return result;
        });
    }
    synchronized boolean readCampaignDeployment(int stageId) {
        String session=bearer;
        if (session==null || stageId<1) return false;
        campaignDeployment=null;
        return begin(() -> {
            JSONObject value=request("GET","/api/local-dev/v1/campaign/deployment/"+stageId,session,null);
            if (value.getLong("characterId")<1 || value.getLong("revision")<1 ||
                    value.getInt("stageId")!=stageId || !value.has("heroes"))
                throw new RequestFailure("invalid_deployment");
            value.put("characterId",Long.toString(value.getLong("characterId")));
            value.put("revision",Long.toString(value.getLong("revision")));
            JSONArray heroes=value.getJSONArray("heroes");
            for (int index=0; index<heroes.length(); index++) {
                JSONObject entry=heroes.getJSONObject(index);
                JSONObject hero=entry.getJSONObject("hero");
                hero.put("id",Long.toString(hero.getLong("id")));
            }
            Result result=new Result("ok",null,null);
            result.campaignDeployment=value.toString();
            return result;
        });
    }
    synchronized boolean readGrowth() {
        String session=bearer;
        if (session==null) return false;
        return begin(() -> {
            JSONObject value=request("GET","/api/local-dev/v1/growth",session,null);
            value.put("revision",Long.toString(value.getLong("revision")));
            Result result=new Result("ok",null,null);
            result.growth=value.toString();
            return result;
        });
    }

    synchronized boolean claimGrowth(int tier, String revision, String config) {
        String session=bearer;
        if (session==null || tier<1) return false;
        return begin(() -> {
            long before=Long.parseLong(revision);
            JSONObject receipt=request("POST","/api/local-dev/v1/growth/claim",session,
                new JSONObject().put("level",tier).put("revision",before).put("configRevision",config));
            if (receipt.getInt("level")!=tier || receipt.getLong("revision")!=before+1)
                throw new RequestFailure("stale_profile");
            return new Result("ok",null,readProfile(session));
        });
    }
    synchronized boolean levelUp(String hero, String mode, String revision, String config, int costIndex) {
        String session = bearer;
        if (session == null || costIndex < -1 || !("single".equals(mode) || "auto".equals(mode))) return false;
        return begin(() -> {
            JSONObject payload=new JSONObject().put("heroId",Long.parseLong(hero)).put("mode",mode)
                .put("revision",Long.parseLong(revision)).put("configRevision",config);
            if (costIndex >= 0) payload.put("costIndex",costIndex);
            return mutate(session, ROSTER + "/level-up",payload);
        });
    }

    synchronized boolean levelCheck(String hero) {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> progression(session,hero,false));
    }

    synchronized boolean readAssets() {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> {
            JSONObject result = request("GET", "/api/local-dev/v1/inventory/owned", session, null);
            result.put("revision", Long.toString(result.getLong("revision")));
            JSONArray stacks = result.getJSONArray("fragments");
            for (int index = 0; index < stacks.length(); index++) {
                JSONObject row = stacks.getJSONObject(index);
                row.put("quantity", Long.toString(row.getLong("quantity")));
            }
            JSONArray gear = result.getJSONArray("equipment");
            for (int index = 0; index < gear.length(); index++) {
                JSONObject row = gear.getJSONObject(index);
                for (String key : new String[]{"id","heroId","revision"}) {
                    if (!row.isNull(key)) row.put(key, Long.toString(row.getLong(key)));
                }
            }
            return new Result("ok",null,null,null,null,null,result.toString());
        });
    }

    synchronized boolean expandBag(String bag, int purchases, String revision, String policy) {
        String session = bearer;
        if (session == null || !("hero".equals(bag) || "equipment".equals(bag))) return false;
        return begin(() -> mutate(session, "/api/local-dev/v1/inventory/expand", new JSONObject()
                .put("bag",bag).put("purchases",purchases).put("revision",Long.parseLong(revision))
                .put("policyRevision",policy)));
    }

    synchronized boolean sellItems(String selection,String revision,String config) {
        return submitStacks("/api/local-dev/v1/inventory/sell",selection,revision,config);
    }

    synchronized boolean openBoxes(String selection,String revision,String config) {
        return submitStacks("/api/local-dev/v1/inventory/open-boxes",selection,revision,config);
    }

    private boolean submitStacks(String route,String selection,String revision,String config) {
        String session=bearer;
        if (session==null || selection==null || !selection.matches("[0-9:,]+") ||
                config==null || !config.matches("[a-f0-9]{64}")) return false;
        JSONArray stacks=new JSONArray();
        int last=0;
        try {
            for (String pair:selection.split(",",-1)) {
                String[] fields=pair.split(":",-1);
                if (fields.length!=2) return false;
                int id=Integer.parseInt(fields[0]);
                long count=Long.parseLong(fields[1]);
                if (id<=last || count<=0) return false;
                last=id;
                stacks.put(new JSONObject().put("templateId",id).put("quantity",count));
            }
            long expected=Long.parseLong(revision);
            return begin(() -> mutate(session,route,new JSONObject()
                .put("stacks",stacks).put("revision",expected).put("configRevision",config)));
        } catch (JSONException | NumberFormatException invalid) { return false; }
    }

    synchronized boolean useDirect(int template, int count, String revision, String config) {
        return useLot(template,count,-1,revision,config,null);
    }

    synchronized boolean useLot(int template, int count, int index, String revision, String config, String lot) {
        String session=bearer;
        if (session==null || template<=20000 || template>30000 || count<1 || index< -1 ||
                (index<0 && count>99999) || (lot!=null && !lot.matches("[1-9][0-9]{0,18}"))) return false;
        return begin(() -> {
            JSONObject body=new JSONObject().put("templateId",template).put("count",count);
            if (index>=0) body.put("choiceIndex",index);
            if (lot!=null) body.put("lotId",Long.parseLong(lot));
            body.put("revision",Long.parseLong(revision)).put("configRevision",config);
            return mutate(session,"/api/local-dev/v1/inventory/use",body);
        });
    }

    synchronized boolean useChoice(int template, int count, int index, String revision, String config) {
        return index>=0 && useLot(template,count,index,revision,config,null);
    }

    synchronized boolean compose(int template, int count, String revision, String config) {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> {
            JSONObject data = new JSONObject().put("templateId",template).put("count",count)
                    .put("revision",Long.parseLong(revision)).put("configRevision",config);
            return mutate(session,"/api/local-dev/v1/inventory/compose",data);
        });
    }

    synchronized boolean changeEquipment(int slot, String hero, String item, String revision, String itemRevision,
                                         int equip, int fromSlot, String replaceId, String replaceRevision) {
        String session = bearer;
        if (session == null || (equip != 0 && equip != 1) || fromSlot < 0 || fromSlot > 6 ||
                replaceId.isEmpty() != replaceRevision.isEmpty()) return false;
        return begin(() -> {
            JSONObject data = new JSONObject().put("slot",slot)
                .put("heroId",Long.parseLong(hero)).put("equipmentId",Long.parseLong(item))
                .put("revision",Long.parseLong(revision)).put("equipmentRevision",Long.parseLong(itemRevision))
                .put("equip",equip == 1);
            if (fromSlot != 0) data.put("fromSlot",fromSlot);
            if (!replaceId.isEmpty()) data.put("replaceId",Long.parseLong(replaceId))
                    .put("replaceRevision",Long.parseLong(replaceRevision));
            return mutate(session,"/api/local-dev/v1/equipment/change",data);
        });
    }

    synchronized boolean removeHero(int slot, String hero, String revision) {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> mutate(session,FORMATION + "/remove",new JSONObject().put("slot",slot)
                .put("heroId",Long.parseLong(hero)).put("revision",Long.parseLong(revision))));
    }

    private static Result mutate(String session, String path, JSONObject data) throws IOException, JSONException, RequestFailure {
        // The character revision changes on each accepted action. Retrying the
        // same action after a lost response reuses the receipt for that revision.
        String key = UUID.nameUUIDFromBytes((path + data.toString()).getBytes(StandardCharsets.UTF_8)).toString();
        JSONObject receipt = request("POST",path,session,data.put("requestId",key));
        if (receipt.getLong("revision") != data.getLong("revision") + 1)
            throw new RequestFailure("stale_profile");
        return new Result("ok",null,readProfile(session));
    }

    synchronized String fashionQuote() { return fashionCost; }

    synchronized boolean readFashionCost(int id) {
        String session=bearer, snapshot=profile;
        if (session==null || snapshot==null || id<1) return false;
        return begin(() -> {
            JSONObject quote=request("GET",FASHION_STRENGTH+"?fashionId="+id,session,null);
            if (quote.getInt("fashionId")!=id || quote.getLong("revision")!=new JSONObject(snapshot).getLong("revision"))
                throw new RequestFailure("stale_profile");
            for (String key : new String[]{"revision","held","copper","cost"})
                quote.put(key,Long.toString(quote.getLong(key)));
            Result result=new Result("ok",null,null);
            result.fashionCost=quote.toString();
            return result;
        });
    }

    synchronized boolean strengthenFashion(int id, int level, String revision, String config) {
        String session=bearer, snapshot=profile, cached=fashionCost;
        if (session==null || snapshot==null || cached==null || id<1 || level<1 || revision==null || config==null)
            return false;
        return begin(() -> {
            JSONObject quote=new JSONObject(cached);
            long version=new JSONObject(snapshot).getLong("revision");
            if (quote.getInt("fashionId")!=id || quote.getInt("level")!=level || !quote.isNull("reason") ||
                    !revision.equals(Long.toString(version)) || quote.getLong("revision")!=version ||
                    !config.equals(quote.getString("configRevision"))) throw new RequestFailure("stale_profile");
            return mutate(session,FASHION_STRENGTH,new JSONObject().put("fashionId",id).put("level",level)
                    .put("revision",version).put("configRevision",config));
        });
    }

    private static int bookOutfit(JSONArray slots, int page, int slot) throws JSONException {
        for (int i=0; i<slots.length(); i++) {
            JSONObject row=slots.getJSONObject(i);
            if (row.getInt("bookId")==page && row.getInt("slotId")==slot) return row.getInt("fashionId");
        }
        return 0;
    }

    synchronized boolean changeBook(int page, int target, int fashion, int source, String revision, String catalog) {
        String session=bearer, snapshot=profile;
        if (session==null || snapshot==null || page<1 || target<1 || source<0 || fashion<0 || source==target
                || (source!=0 && fashion!=0) || catalog==null || revision==null) return false;
        return begin(() -> {
            JSONObject owner=new JSONObject(snapshot), before=owner.getJSONObject("wardrobe");
            long version=owner.getLong("revision");
            if (!revision.equals(Long.toString(version)) ||
                    !catalog.equals(before.getJSONObject("brightBookEffects").getString("revision")))
                throw new RequestFailure("stale_profile");
            JSONArray slots=before.getJSONArray("brightBook");
            int old=bookOutfit(slots,page,target);
            int next=source==0 ? fashion : bookOutfit(slots,page,source);
            if ((source!=0 && next==0) || (next==0 && old==0)) throw new RequestFailure("book_slot_empty");
            JSONObject input=new JSONObject().put("bookId",page).put("slotId",target)
                    .put("fashionId",fashion).put("sourceSlotId",source)
                    .put("revision",version).put("catalogRevision",catalog);
            JSONObject updated=request("PUT",PROFILE+"/bright-book",session,input);
            JSONObject after=updated.getJSONObject("wardrobe");
            JSONArray result=after.getJSONArray("brightBook");
            if (updated.getLong("uid")!=owner.getLong("uid") || updated.getLong("revision")!=version+1 ||
                    !catalog.equals(after.getJSONObject("brightBookEffects").getString("revision")) ||
                    bookOutfit(result,page,target)!=next || (source!=0 && bookOutfit(result,page,source)!=old))
                throw new RequestFailure("stale_profile");
            return new Result("ok",null,checkedProfile(updated));
        });
    }

    synchronized boolean setFashionVisual(int fashionId, String catalogRevision) {
        String session=bearer;
        String snapshot=profile;
        if (session==null || snapshot==null || fashionId<=0 || catalogRevision==null) return false;
        return begin(() -> {
            JSONObject owner=new JSONObject(snapshot);
            JSONObject wardrobe=owner.getJSONObject("wardrobe");
            if (!catalogRevision.equals(wardrobe.getString("revision")))
                throw new RequestFailure("stale_wardrobe");
            JSONObject input=new JSONObject().put("fashionId",fashionId).put("slot","visual")
                    .put("revision",owner.getLong("revision")).put("catalogRevision",catalogRevision);
            JSONObject result=request("PUT",PROFILE+"/fashion",session,input);
            JSONObject updated=result.getJSONObject("wardrobe");
            if (result.getLong("uid")!=owner.getLong("uid") || updated.getInt("visualId")!=fashionId
                    || !catalogRevision.equals(updated.getString("revision")))
                throw new RequestFailure("stale_profile");
            return new Result("ok",null,checkedProfile(result));
        });
    }

    synchronized boolean setFrame(int frameId) {
        String session = bearer;
        String snapshot = profile;
        if (session == null || snapshot == null) return false;
        return begin(() -> {
            JSONObject input = new JSONObject().put("frameId", frameId)
                    .put("revision", new JSONObject(snapshot).getLong("revision"));
            JSONObject result = request("PUT", PROFILE + "/head-frame", session, input);
            if (result.getInt("head_frame") != frameId) throw new JSONException("Unexpected head frame.");
            return new Result("ok", null, checkedProfile(result));
        });
    }

    private static void bindFormationRevision(String board, JSONObject input) throws JSONException, RequestFailure {
        if (board == null) throw new RequestFailure("stale_profile");
        JSONObject snapshot = new JSONObject(board);
        if (snapshot.getLong("revision") != input.getLong("revision")) throw new RequestFailure("stale_profile");
        // Hosts with only the legacy slots route may omit the schedule hash.
        if (!snapshot.isNull("configRevision")) input.put("configRevision", snapshot.getString("configRevision"));
    }

    synchronized boolean arrange(String cells, String revision, String schedule) {
        String session=bearer;
        if (session==null || cells==null || !cells.matches("[0-9]{1,19}(,[0-9]{1,19}){5}")) return false;
        return begin(() -> {
            JSONArray heroes=new JSONArray();
            for (String id: cells.split(",")) heroes.put(Long.parseLong(id));
            return mutate(session,FORMATION+"/lineup",new JSONObject().put("heroes",heroes)
                .put("revision",Long.parseLong(revision)).put("configRevision",schedule));
        });
    }

    synchronized boolean placeHero(int slot, String heroId, String revision, String expectedHero) {
        String session = bearer;
        String board = formation;
        if (session == null) return false;
        return begin(() -> {
            JSONObject input = new JSONObject().put("heroId", Long.parseLong(heroId))
                    .put("revision", Long.parseLong(revision));
            if (!expectedHero.isEmpty()) input.put("expectedHeroId", Long.parseLong(expectedHero));
            bindFormationRevision(board, input);
            JSONObject result = request("PUT", FORMATION + "/slots/" + slot, session, input);
            return new Result("ok", null, null, null, formationPayload(result));
        });
    }

    synchronized boolean swapHeroes(int first, int second, String firstHero, String secondHero, String revision) {
        String session = bearer;
        String board = formation;
        if (session == null) return false;
        return begin(() -> {
            JSONObject input = new JSONObject().put("firstSlot", first).put("secondSlot", second)
                    .put("firstHeroId", Long.parseLong(firstHero)).put("secondHeroId", Long.parseLong(secondHero))
                    .put("revision", Long.parseLong(revision));
            bindFormationRevision(board, input);
            JSONObject result = request("POST", FORMATION + "/swap", session, input);
            return new Result("ok", null, null, null, formationPayload(result));
        });
    }

    synchronized boolean rename(String name) {
        String session = bearer;
        String snapshot = profile;
        if (session == null || snapshot == null) return false;
        return begin(() -> {
            JSONObject input = new JSONObject().put("name", name)
                    .put("revision", new JSONObject(snapshot).getLong("revision"));
            JSONObject result = request("PUT", PROFILE + "/name", session, input);
            return new Result("ok", null, checkedProfile(result));
        });
    }

    synchronized String roster() {
        return roster;
    }

    synchronized boolean formation(int slot, String revision) {
        String session = bearer;
        if (session == null) return false;
        return begin(() -> {
            JSONObject input = new JSONObject().put("slot", slot)
                    .put("revision", Long.parseLong(revision));
            return new Result("ok", null, checkedProfile(request("PUT", FORMATION, session, input)));
        });
    }

    private boolean begin(Work action) {
        if (pending != null) return false;
        recruitment=null;
        shopMaterials=null;
        pending = worker.submit(() -> {
            try {
                return action.run();
            } catch (RequestFailure failure) {
                return new Result(failure.code, null, null);
            } catch (IOException | JSONException failure) {
                return new Result("server_unavailable", null, null);
            }
        });
        return true;
    }

    synchronized String poll() {
        if (pending == null) return "server_unavailable";
        if (!pending.isDone()) return "pending";
        try {
            Result result = pending.get();
            boolean rejected="device_revoked".equals(result.status);
            if (rejected && devices!=null) devices.clear();
            if (rejected || "invalid_session".equals(result.status) || result.bearer != null) {
                bearer = null;
                profile = null;
                roster = null;
                formation = null;
                bag = null;
                assets = null;
                level = null;
                growth = null;
                campaign = null;
                campaignDeployment = null;
                evolution = null;
                reinforcement = null;
                refinement = null;
            }
            if (result.bearer != null) bearer = result.bearer;
            if (result.profile != null) {
                profile = result.profile;
                campaign = null;
                campaignDeployment = null;
            }
            if (result.roster != null) roster = result.roster;
            if (result.formation != null) formation = result.formation;
            if (result.bag != null) bag = result.bag;
            if (result.assets != null) assets = result.assets;
            if (result.level != null) level = result.level;
            if (result.growth != null) growth = result.growth;
            if (result.campaign != null) campaign = result.campaign;
            if (result.campaignDeployment != null) campaignDeployment = result.campaignDeployment;
            fashionCost=result.fashionCost;
            recruitment=result.recruitment;
            shopMaterials=result.shopMaterials;
            if (result.evolution != null) evolution = result.evolution;
            if (result.reinforcement != null) reinforcement = result.reinforcement;
            if (result.refinement != null) refinement = result.refinement;
            return result.status;
        } catch (InterruptedException failure) {
            Thread.currentThread().interrupt();
            return "server_unavailable";
        } catch (ExecutionException failure) {
            return "server_unavailable";
        } finally {
            pending = null;
            restoring = false;
        }
    }

    synchronized void signOut() {
        loginEpoch++;
        restoring=false;
        String saved=null;
        if (devices!=null) {
            try { saved=devices.read(); } catch (Exception ignored) { }
            devices.clear();
        }
        final String device=saved;
        String ending = bearer;
        bearer = null;
        profile = null;
        roster = null;
        formation = null;
        bag = null;
        assets = null;
        level = null;
        growth = null;
        campaign = null;
        campaignDeployment = null;
        evolution = null;
        reinforcement = null;
        refinement = null;
        if (pending != null) pending.cancel(true);
        recruitment=null;
        shopMaterials=null;
        fashionCost=null;
        pending = null;
        if (device != null || ending != null) {
            worker.submit(() -> {
                try {
                    if (device!=null) request("DELETE","/api/sessions/device",device,null);
                    else request("DELETE", "/api/sessions/current", ending, null);
                }
                catch (IOException | JSONException | RequestFailure ignored) { }
            });
        }
    }

    synchronized String profile() {
        return profile == null ? INVALID_PROFILE : profile;
    }

    private static String readProfile(String session) throws IOException, JSONException, RequestFailure {
        return checkedProfile(request("GET", PROFILE, session, null));
    }

    // LuaJIT numbers cannot represent every SQLite INTEGER identifier exactly.
    private static String readRoster(String session) throws IOException, JSONException, RequestFailure {
        return rosterPayload(request("GET", ROSTER, session, null));
    }

    private static String rosterPayload(JSONObject result) throws JSONException {
        JSONArray heroes = result.getJSONArray("heroes");
        for (int index = 0; index < heroes.length(); index++) {
            JSONObject hero = heroes.getJSONObject(index);
            hero.put("id", Long.toString(hero.getLong("id")));
        }
        return result.toString();
    }

    private static String formationPayload(JSONObject result) throws JSONException {
        result.put("revision", Long.toString(result.getLong("revision")));
        JSONArray slots = result.getJSONArray("slots");
        for (int index = 0; index < slots.length(); index++) {
            JSONObject slot = slots.getJSONObject(index);
            if (!slot.isNull("heroId")) slot.put("heroId", Long.toString(slot.getLong("heroId")));
        }
        return result.toString();
    }

    private static String checkedProfile(JSONObject result) throws JSONException {
        String status = result.getString("status");
        if (status.equals("ok")) {
            if (result.getLong("uid") < 1 || result.getLong("revision") < 1) {
                throw new JSONException("Invalid profile.");
            }
        } else if (!status.equals("missing")) {
            throw new JSONException("Unknown profile state.");
        }
        return result.toString();
    }

    private static JSONObject request(String method, String path, String session, JSONObject input)
            throws IOException, JSONException, RequestFailure {
        HttpURLConnection connection = (HttpURLConnection) new URL(DevEndpoint.URL + path).openConnection(Proxy.NO_PROXY);
        connection.setInstanceFollowRedirects(false);
        connection.setConnectTimeout(2500);
        connection.setReadTimeout(4500);
        connection.setRequestMethod(method);
        connection.setRequestProperty("Accept", "application/json");
        if (!contentRevision.isEmpty()) connection.setRequestProperty("X-Content-Revision",contentRevision);
        if (session != null) connection.setRequestProperty("Authorization", "Bearer " + session);
        try {
            if (input != null) {
                byte[] body = input.toString().getBytes(StandardCharsets.UTF_8);
                connection.setDoOutput(true);
                connection.setRequestProperty("Content-Type", "application/json; charset=utf-8");
                connection.setFixedLengthStreamingMode(body.length);
                try (OutputStream stream = connection.getOutputStream()) {
                    stream.write(body);
                }
            }

            int status = connection.getResponseCode();
            if (status == 204) return new JSONObject();
            if (status >= 200 && status < 300) return response(connection.getInputStream());
            JSONObject problem = response(connection.getErrorStream());
            String code = problem.optString("error").replace('-', '_');
            if (code.matches("[a-z_]{1,40}")) throw new RequestFailure(code);
            if (status == 404) throw new RequestFailure("route_unavailable");
            throw new RequestFailure(status == 401 ? "invalid_session" : "server_unavailable");
        } finally {
            connection.disconnect();
        }
    }

    private static JSONObject response(InputStream stream) throws IOException, JSONException {
        if (stream == null) return new JSONObject();
        try (InputStream input = stream; ByteArrayOutputStream bytes = new ByteArrayOutputStream()) {
            byte[] buffer = new byte[4096];
            int length;
            while ((length = input.read(buffer)) != -1) {
                if (length > MAX_RESPONSE - bytes.size()) throw new IOException("Response too large.");
                bytes.write(buffer, 0, length);
            }
            return bytes.size() == 0 ? new JSONObject()
                    : new JSONObject(new String(bytes.toByteArray(), StandardCharsets.UTF_8));
        }
    }

    private interface Work {
        Result run() throws IOException, JSONException, RequestFailure;
    }

    private static final class RequestFailure extends Exception {
        final String code;
        RequestFailure(String code) { this.code = code; }
    }

    private static final class Result {
        final String status;
        final String bearer;
        final String profile;
        final String roster;
        final String formation;
        final String bag;
        final String assets;
        String level;
        String growth;
        String campaign;
        String campaignDeployment;
        String recruitment;
        String evolution;
        String shopMaterials;
        String fashionCost;
        String reinforcement;
        String refinement;

        Result(String status, String bearer, String profile) {
            this(status, bearer, profile, null);
        }

        Result(String status, String bearer, String profile, String roster) {
            this(status, bearer, profile, roster, null);
        }

        Result(String status, String bearer, String profile, String roster, String formation) {
            this(status, bearer, profile, roster, formation, null);
        }

        Result(String status, String bearer, String profile, String roster, String formation, String bag) {
            this(status,bearer,profile,roster,formation,bag,null);
        }

        Result(String status, String bearer, String profile, String roster, String formation, String bag, String assets) {
            this.status = status;
            this.bearer = bearer;
            this.profile = profile;
            this.roster = roster;
            this.formation = formation;
            this.bag = bag;
            this.assets = assets;
        }
    }
}
