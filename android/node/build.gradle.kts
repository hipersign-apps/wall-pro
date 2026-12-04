plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

// 1.5 display node player for Android boxes (Android TV and plain Android): pairs with a Wall Pro controller and plays
// its part of a wall full screen. Same build number and signing key as the Share app (see .github/workflows/build.yml).
val buildNumber = (System.getenv("BUILD_NUMBER") ?: "1").toInt()
val keystoreFile = System.getenv("SHARE_KEYSTORE")?.let { file(it) }

android {
    namespace = "com.hipersign.node"
    compileSdk = 35
    defaultConfig {
        applicationId = "com.hipersign.node"
        minSdk = 24
        targetSdk = 35
        versionCode = buildNumber
        versionName = "1.0.$buildNumber"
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
    implementation("androidx.media3:media3-exoplayer:1.5.1")       // ExoPlayer (Apache 2.0): MPEG-TS, hardware decoding
    implementation("androidx.media3:media3-ui:1.5.1")
    implementation("io.github.thibaultbee.srtdroid:srtdroid-core:1.8.5")   // SRT with encryption (Apache 2.0 / MPL 2.0)
    implementation("com.squareup.okhttp3:okhttp:4.12.0")          // WebSocket to the controller (Apache 2.0)
    implementation("androidx.core:core-ktx:1.13.1")
}
