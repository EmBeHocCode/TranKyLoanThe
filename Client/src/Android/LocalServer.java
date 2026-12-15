package vn.trankyloan.the.offline.nativeui;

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
import java.util.concurrent.ExecutionException;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;

final class LocalServer {
    private static final String PROFILE = "/api/local-dev/v1/profile";
    private static final String FORMATION = "/api/local-dev/v1/formation";
    private static final String INVALID_PROFILE = "{\"status\":\"invalid_session\"}";
    private static final int MAX_RESPONSE = 64 * 1024;

    private final ExecutorService worker = Executors.newSingleThreadExecutor(task -> new Thread(task, "local-game-http"));
    private Future<Result> pending;
    private String bearer;
    private String profile;
    private String roster;

    synchronized boolean authenticate(String username, String password, boolean register) {
        return begin(() -> {
            JSONObject credentials = new JSONObject().put("username", username).put("password", password);
            if (register) {
                request("POST", "/api/accounts", null, credentials);
                return new Result("registered", null, null);
            }

            String signed = request("POST", "/api/sessions", null, credentials).getString("token");
            try {
                String data = readProfile(signed);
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
        return begin(() -> {
            JSONObject result = request("GET", "/api/local-dev/v1/roster", session, null);
            result.getJSONArray("heroes");
            return new Result("ok", null, null, result.toString());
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

    synchronized boolean formation(int slot) {
        String session = bearer;
        String snapshot = profile;
        if (session == null || snapshot == null) return false;
        return begin(() -> {
            JSONObject input = new JSONObject().put("slot", slot)
                    .put("revision", new JSONObject(snapshot).getLong("revision"));
            return new Result("ok", null, checkedProfile(request("PUT", FORMATION, session, input)));
        });
    }

    private boolean begin(Work action) {
        if (pending != null) return false;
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
            if ("invalid_session".equals(result.status)) {
                bearer = null;
                profile = null;
                roster = null;
            }
            if (result.bearer != null) bearer = result.bearer;
            if (result.profile != null) profile = result.profile;
            if (result.roster != null) roster = result.roster;
            return result.status;
        } catch (InterruptedException failure) {
            Thread.currentThread().interrupt();
            return "server_unavailable";
        } catch (ExecutionException failure) {
            return "server_unavailable";
        } finally {
            pending = null;
        }
    }

    synchronized void signOut() {
        String ending = bearer;
        bearer = null;
        profile = null;
        roster = null;
        if (pending != null) pending.cancel(true);
        pending = null;
        if (ending != null) {
            worker.submit(() -> {
                try { request("DELETE", "/api/sessions/current", ending, null); }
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

        Result(String status, String bearer, String profile) {
            this(status, bearer, profile, null);
        }

        Result(String status, String bearer, String profile, String roster) {
            this.status = status;
            this.bearer = bearer;
            this.profile = profile;
            this.roster = roster;
        }
    }
}
