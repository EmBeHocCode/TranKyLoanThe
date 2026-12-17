package vn.trankyloan.the.offline.nativeui;

import android.content.Context;
import android.content.SharedPreferences;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import java.nio.charset.StandardCharsets;
import java.security.KeyStore;
import java.util.Arrays;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

// Android-only boundary. Neither a password nor a bearer token is persisted.
final class DeviceSessionStore implements LocalServer.DeviceStore {
    private static final String ALIAS = "game.device.v1";
    private final SharedPreferences data;
    private final byte[] scope;

    DeviceSessionStore(Context app) {
        data = app.getSharedPreferences(ALIAS, Context.MODE_PRIVATE);
        scope = (app.getPackageName() + "|" + DevEndpoint.URL).getBytes(StandardCharsets.UTF_8);
    }

    private SecretKey key(boolean create) throws Exception {
        KeyStore keys = KeyStore.getInstance("AndroidKeyStore");
        keys.load(null);
        if (keys.containsAlias(ALIAS)) return (SecretKey) keys.getKey(ALIAS, null);
        if (!create) throw new java.security.KeyStoreException();
        KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore");
        generator.init(new KeyGenParameterSpec.Builder(ALIAS,
                KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setKeySize(256).setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
        return generator.generateKey();
    }

    public void save(String device) throws Exception {
        if (!device.matches("[0-9a-f]{64}")) throw new java.io.IOException();
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.ENCRYPT_MODE, key(true));
        cipher.updateAAD(scope);
        byte[] iv = cipher.getIV();
        if (iv.length != 12) throw new java.io.IOException();
        byte[] encrypted = cipher.doFinal(device.getBytes(StandardCharsets.US_ASCII));
        byte[] blob = Arrays.copyOf(iv, iv.length + encrypted.length);
        System.arraycopy(encrypted, 0, blob, iv.length, encrypted.length);
        if (!data.edit().putString("device",Base64.encodeToString(blob,Base64.NO_WRAP)).commit())
            throw new java.io.IOException();
    }

    public String read() throws Exception {
        String raw = data.getString("device", null);
        if (raw == null) return null;
        byte[] blob = Base64.decode(raw, Base64.NO_WRAP);
        if (blob.length != 92) throw new java.io.IOException();
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.DECRYPT_MODE, key(false), new GCMParameterSpec(128, blob, 0, 12));
        cipher.updateAAD(scope);
        String device = new String(cipher.doFinal(blob, 12, blob.length - 12), StandardCharsets.US_ASCII);
        if (!device.matches("[0-9a-f]{64}")) throw new java.io.IOException();
        return device;
    }

    public void clear() {
        if (data.edit().remove("device").commit()) return;
        // Make an old ciphertext unusable even if storage is full.
        try {
            KeyStore keys = KeyStore.getInstance("AndroidKeyStore");
            keys.load(null);
            keys.deleteEntry(ALIAS);
        } catch (Exception failure) {
            throw new IllegalStateException("Device sign-out storage unavailable");
        }
    }
}
