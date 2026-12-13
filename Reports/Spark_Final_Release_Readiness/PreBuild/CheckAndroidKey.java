import java.io.Console;
import java.io.InputStream;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.Key;
import java.security.KeyStore;
import java.security.PrivateKey;
import java.security.SecureRandom;
import java.security.Signature;
import java.security.cert.X509Certificate;
import java.security.interfaces.RSAKey;
import java.security.interfaces.ECKey;
import java.util.Arrays;

class CheckAndroidKey {
    public static void main(String[] args) throws Exception {
        Path report = Path.of(args[2]);
        Console console = System.console();
        if (console == null) {
            System.err.println("Run this check in a local terminal with an interactive console.");
            return;
        }
        char[] storePassword = null;
        char[] keyPassword = null;
        try {
            storePassword = console.readPassword("Existing Android keystore password: ");
            if (storePassword == null) return;
            KeyStore store = KeyStore.getInstance("PKCS12");
            try (InputStream source = Files.newInputStream(Path.of(args[0]))) {
                store.load(source, storePassword);
            }
            String alias = args[1];
            if (!store.entryInstanceOf(alias, KeyStore.PrivateKeyEntry.class))
                throw new IllegalStateException("The configured alias does not name a private key entry.");
            keyPassword = console.readPassword("Existing key password (Enter to reuse the keystore password): ");
            if (keyPassword == null) return;
            Key recovered = store.getKey(alias, keyPassword.length == 0 ? storePassword : keyPassword);
            if (!(recovered instanceof PrivateKey))
                throw new IllegalStateException("The configured alias has no accessible private key.");
            PrivateKey privateKey = (PrivateKey) recovered;
            X509Certificate certificate = (X509Certificate) store.getCertificate(alias);
            certificate.checkValidity();
            String algorithm;
            int keyBits;
            if (privateKey instanceof RSAKey) {
                keyBits = ((RSAKey) privateKey).getModulus().bitLength();
                algorithm = "SHA256withRSA";
                if (keyBits < 2048) throw new IllegalStateException("RSA key is smaller than 2048 bits.");
            } else if (privateKey instanceof ECKey) {
                keyBits = ((ECKey) privateKey).getParams().getCurve().getField().getFieldSize();
                algorithm = "SHA256withECDSA";
                if (keyBits < 256) throw new IllegalStateException("EC key is smaller than 256 bits.");
            } else {
                throw new IllegalStateException("The configured key is outside this RSA and EC check.");
            }
            byte[] challenge = new byte[32];
            new SecureRandom().nextBytes(challenge);
            Signature check = Signature.getInstance(algorithm);
            check.initSign(privateKey);
            check.update(challenge);
            byte[] signed = check.sign();
            check.initVerify(certificate.getPublicKey());
            check.update(challenge);
            if (!check.verify(signed)) throw new IllegalStateException("Certificate and private key do not match.");
            Files.writeString(report, "PASS Android JDK loaded the PKCS12 store with authentication.\n"
                + "PASS The configured alias resolves to an authenticated private key.\n"
                + "PASS The X.509 certificate is currently valid and verifies an in-memory "
                + algorithm + " signature (" + keyBits + " bits).\n");
            console.printf("Android signing key check passed. No APK or AAB was created.%n");
        } catch (Exception error) {
            String detail = error instanceof IllegalStateException ? error.getMessage() : error.getClass().getSimpleName();
            Files.writeString(report, "FAIL " + detail + "\n");
            console.printf("Android signing key check failed. %s%n", detail);
        } finally {
            if (storePassword != null) Arrays.fill(storePassword, '\0');
            if (keyPassword != null) Arrays.fill(keyPassword, '\0');
        }
    }
}
