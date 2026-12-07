plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

// 1.9 RoomBook Panel: the door display of one bookable room, on any Android 8 or later tablet or commercial PoE panel.
// The screen itself is console/door.html, bundled into the app (so it works offline); the app adds kiosk mode, start on
// boot, native requests (pinned self-signed certificates), the LED bar and updates from the server.
// Same build number and signing key as the other Hipersign Android apps (see .github/workflows/build.yml).
val buildNumber = (System.getenv("BUILD_NUMBER") ?: "1").toInt()
val keystoreFile = System.getenv("SHARE_KEYSTORE")?.let { file(it) }

val doorAssets = layout.buildDirectory.dir("generated/door/assets")
val copyDoor by tasks.registering(Copy::class) {
    from(rootProject.file("../console/door.html"))
    into(doorAssets)
}

android {
    namespace = "com.hipersign.roombook"
    compileSdk = 35
    defaultConfig {
        applicationId = "com.hipersign.roombook"
        minSdk = 26
        targetSdk = 35
        versionCode = buildNumber
        versionName = "1.9.$buildNumber"
    }
    sourceSets["main"].assets.srcDir(doorAssets)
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
tasks.named("preBuild") { dependsOn(copyDoor) }

dependencies {
    implementation("androidx.webkit:webkit:1.12.1")               // WebViewAssetLoader (Apache 2.0)
    implementation("com.squareup.okhttp3:okhttp:4.12.0")          // requests to the server (Apache 2.0)
    implementation("androidx.core:core-ktx:1.13.1")
}
