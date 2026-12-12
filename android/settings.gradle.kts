pluginManagement {
    repositories { google(); mavenCentral(); gradlePluginPortal() }
}
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories { google(); mavenCentral() }
}
rootProject.name = "HipersignShare"
include(":app")
include(":node")   // 1.5: Hipersign Display Node for Android boxes
include(":roombook")   // 1.9: RoomBook Panel, the door display of a bookable room (any Android 8+ device)
include(":signage")   // 12 Dec 2026: Hipersign Sign Pro player (HS-Media Box and any Android 7+ box or display)
