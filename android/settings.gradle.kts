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
