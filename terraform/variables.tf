variable "project_id" {
  description = "GCP Project ID"
  type        = string
  default     = "loyal-mason-518511-d4"
}

variable "region" {
  description = "GCP region for regional resources (Artifact Registry, GKE Autopilot)"
  type        = string
  default     = "asia-south1"
}

variable "zone" {
  description = "GCP zone for the MongoDB VM"
  type        = string
  default     = "asia-south1-a"
}

variable "cluster_name" {
  description = "GKE Autopilot cluster name"
  type        = string
  default     = "ai-support-cluster"
}

variable "artifact_repo_name" {
  description = "Artifact Registry Docker repository name"
  type        = string
  default     = "ai-support-repo"
}

variable "mongo_vm_name" {
  description = "Compute Engine VM name for MongoDB"
  type        = string
  default     = "mongo-server"
}

variable "k8s_namespace" {
  description = "Kubernetes namespace hosting AISupportBot.API"
  type        = string
  default     = "ai-support"
}

variable "secret_names" {
  description = "Empty Secret Manager secret containers to create (values added separately)"
  type        = list(string)
  default = [
    "google-client-id",
    "google-client-secret",
    "google-refresh-token",
    "mongo-database-url",
    "openai-api-key",
    "dashboard-username",
    "dashboard-password",
  ]
}
