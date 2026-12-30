plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

// 12 Dec 2026: Hipersign Signage player for Android (HS-Media Box, Android TV boxes and sticks, commercial displays).
// It plays the server's /signage page full screen in a kiosk, starts on boot, keeps the page in its cache so it comes
// back after a power cut even when the server cannot be reached, and pins a self-signed server certificate.
// Same build number and signing key as the other Hipersign Android apps (see .github/workflows/build.yml).
val buildNumber = (System.getenv("BUILD_NUMBER") ?: "1").toInt()
val keystoreFile = System.getenv("SHARE_KEYSTORE")?.let { file(it) }

android {
    namespace = "com.hipersign.signage"
    compileSdk = 35
    defaultConfig {
        applicationId = "com.hipersign.signage"
        minSdk = 24
        targetSdk = 35
        versionCode = buildNumber
        versionName = "1.0.$buildNumber"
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
    implementation("androidx.core:core-ktx:1.13.1")
    implementation("androidx.media3:media3-exoplayer:1.5.1")   // 30 Dec 2026: the app's own video player (Apache 2.0), as in :node
}
