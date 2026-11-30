plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

// CI passes the build number; the release key comes from environment variables (see .github/workflows/build.yml).
val buildNumber = (System.getenv("BUILD_NUMBER") ?: "1").toInt()
val keystoreFile = System.getenv("SHARE_KEYSTORE")?.let { file(it) }

android {
    namespace = "com.hipersign.share"
    compileSdk = 35
    defaultConfig {
        applicationId = "com.hipersign.share"
        minSdk = 26
        targetSdk = 35
        versionCode = buildNumber
        versionName = "1.0.$buildNumber"
        // Phones are ARM; x86_64 only for the emulator test in CI (ABI_ALL=1).
        ndk { abiFilters += if (System.getenv("ABI_ALL") == "1") listOf("arm64-v8a", "armeabi-v7a", "x86_64") else listOf("arm64-v8a", "armeabi-v7a") }
    }
    signingConfigs {
        if (keystoreFile != null && keystoreFile.exists()) {
            create("release") {
                storeFile = keystoreFile
                storePassword = System.getenv("SHARE_KEYSTORE_PASSWORD")
                keyAlias = System.getenv("SHARE_KEY_ALIAS") ?: "hipersign-share"
                keyPassword = System.getenv("SHARE_KEYSTORE_PASSWORD")
            }
        }
    }
    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = signingConfigs.findByName("release") ?: signingConfigs.getByName("debug")
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
}

dependencies {
    implementation("io.getstream:stream-webrtc-android:1.3.10")   // Google's WebRTC for Android, Apache 2.0 / BSD
    implementation("com.squareup.okhttp3:okhttp:4.12.0")          // WebSocket to the room (Apache 2.0)
    implementation("androidx.activity:activity-ktx:1.9.3")
    implementation("androidx.core:core-ktx:1.13.1")
    implementation("com.journeyapps:zxing-android-embedded:4.3.0")  // QR scanner for the room screen's code (Apache 2.0)
}
