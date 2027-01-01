# Kubernetes workloads managed entirely by Terraform (low-cost testing configuration).

resource "kubernetes_namespace" "ai_support" {
  metadata {
    name = var.k8s_namespace
    labels = {
      "app.kubernetes.io/part-of" = "ai-customer-support"
    }
  }

  depends_on = [google_container_cluster.autopilot]
}

resource "kubernetes_config_map" "aisupport_config" {
  metadata {
    name      = "aisupport-config"
    namespace = kubernetes_namespace.ai_support.metadata[0].name
  }

  data = {
    AISETTINGS__POLL_INTERVAL_SECONDS = "30"
    AISETTINGS__CLASSIFIER_MODEL      = "gpt-4o-mini"
    AISETTINGS__AGENT_MODEL           = "gpt-4o"
  }
}

resource "kubernetes_deployment" "aisupport_api" {
  metadata {
    name      = "aisupport-api"
    namespace = kubernetes_namespace.ai_support.metadata[0].name
    labels = {
      app = "aisupport-api"
    }
  }

  spec {
    replicas = 1

    selector {
      match_labels = {
        app = "aisupport-api"
      }
    }

    template {
      metadata {
        labels = {
          app = "aisupport-api"
        }
      }

      spec {
        node_selector = {
          "cloud.google.com/gke-spot" = "true"
        }

        container {
          name  = "aisupport-api"
          image = "${var.region}-docker.pkg.dev/${var.project_id}/${google_artifact_registry_repository.docker_repo.repository_id}/aisupport-api:v1"

          port {
            container_port = 8080
          }

          env_from {
            config_map_ref {
              name = kubernetes_config_map.aisupport_config.metadata[0].name
            }
          }

          env_from {
            secret_ref {
              name = "aisupport-secrets"
            }
          }

          resources {
            requests = {
              cpu    = "250m"
              memory = "512Mi"
            }
            limits = {
              cpu    = "500m"
              memory = "1Gi"
            }
          }

          # Uncomment after populating Secret Manager values and enabling SecretProviderClass below:
          # volume_mount {
          #   name       = "gcp-secrets-volume"
          #   mount_path = "/mnt/secrets"
          #   read_only  = true
          # }
        }

        # Uncomment after populating Secret Manager values and enabling SecretProviderClass below:
        # volume {
        #   name = "gcp-secrets-volume"
        #   csi {
        #     driver    = "secrets-store-gke.csi.k8s.io"
        #     read_only = true
        #     volume_attributes = {
        #       secretProviderClass = "aisupport-gcp-secrets"
        #     }
        #   }
        # }
      }
    }
  }

  depends_on = [google_artifact_registry_repository.docker_repo]
}

# Uses ClusterIP ($0) instead of LoadBalancer (~$18/mo) for low-cost testing.
# Access locally with:
#   kubectl -n ai-support port-forward svc/aisupport-api-service 8080:80
resource "kubernetes_service" "aisupport_api_service" {
  metadata {
    name      = "aisupport-api-service"
    namespace = kubernetes_namespace.ai_support.metadata[0].name
  }

  spec {
    type = "ClusterIP"

    selector = {
      app = "aisupport-api"
    }

    port {
      port        = 80
      target_port = 8080
    }
  }
}

# Maps GCP Secret Manager secrets into Kubernetes Secret `aisupport-secrets`.
# Uncomment after you add secret versions in Secret Manager (via Console or gcloud secrets versions add).
#
# resource "kubernetes_manifest" "aisupport_gcp_secrets" {
#   manifest = {
#     apiVersion = "secrets-store.csi.x-k8s.io/v1"
#     kind       = "SecretProviderClass"
#     metadata = {
#       name      = "aisupport-gcp-secrets"
#       namespace = kubernetes_namespace.ai_support.metadata[0].name
#     }
#     spec = {
#       provider = "gke"
#       parameters = {
#         secrets = <<-EOT
#           - resourceName: "projects/${var.project_id}/secrets/google-client-id/versions/latest"
#             path: "google-client-id"
#           - resourceName: "projects/${var.project_id}/secrets/google-client-secret/versions/latest"
#             path: "google-client-secret"
#           - resourceName: "projects/${var.project_id}/secrets/google-refresh-token/versions/latest"
#             path: "google-refresh-token"
#           - resourceName: "projects/${var.project_id}/secrets/mongo-database-url/versions/latest"
#             path: "mongo-database-url"
#           - resourceName: "projects/${var.project_id}/secrets/openai-api-key/versions/latest"
#             path: "openai-api-key"
#           - resourceName: "projects/${var.project_id}/secrets/dashboard-username/versions/latest"
#             path: "dashboard-username"
#           - resourceName: "projects/${var.project_id}/secrets/dashboard-password/versions/latest"
#             path: "dashboard-password"
#         EOT
#       }
#       secretObjects = [
#         {
#           secretName = "aisupport-secrets"
#           type       = "Opaque"
#           data = [
#             { objectName = "google-client-id", key = "GOOGLESETTINGS__GOOGLE_CLIENT_ID" },
#             { objectName = "google-client-secret", key = "GOOGLESETTINGS__GOOGLE_CLIENT_SECRET" },
#             { objectName = "google-refresh-token", key = "GOOGLESETTINGS__GOOGLE_REFRESH_TOKEN" },
#             { objectName = "mongo-database-url", key = "MONGOSETTINGS__DATABASE_URL" },
#             { objectName = "openai-api-key", key = "AISETTINGS__OPEN_API_KEY" },
#             { objectName = "dashboard-username", key = "DASHBOARDSETTINGS__USERNAME" },
#             { objectName = "dashboard-password", key = "DASHBOARDSETTINGS__PASSWORD" },
#           ]
#         }
#       ]
#     }
#   }
# }
