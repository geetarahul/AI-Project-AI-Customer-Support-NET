output "mongo_internal_ip" {
  description = "Internal VPC IP of the MongoDB VM (use in MONGOSETTINGS__DATABASE_URL)"
  value       = google_compute_instance.mongo_vm.network_interface[0].network_ip
}

output "gke_cluster_name" {
  description = "GKE Autopilot cluster name"
  value       = google_container_cluster.autopilot.name
}

output "artifact_registry_url" {
  description = "Base URL for pushing Docker images"
  value       = "${var.region}-docker.pkg.dev/${var.project_id}/${google_artifact_registry_repository.docker_repo.repository_id}"
}

output "secret_ids" {
  description = "Secret Manager secret IDs created (populate values via gcloud secrets versions add)"
  value       = [for s in google_secret_manager_secret.app_secrets : s.secret_id]
}
