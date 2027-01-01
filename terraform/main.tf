data "google_project" "current" {}

locals {
  required_services = [
    "compute.googleapis.com",
    "secretmanager.googleapis.com",
    "artifactregistry.googleapis.com",
    "cloudbuild.googleapis.com",
    "container.googleapis.com",
    "iam.googleapis.com",
  ]
}

# 1. Enable required GCP APIs (keep enabled on destroy so teardown never breaks)
resource "google_project_service" "services" {
  for_each           = toset(local.required_services)
  project            = var.project_id
  service            = each.value
  disable_on_destroy = false
}

# 2. Low-cost MongoDB VM (e2-micro + SPOT + single 15GB pd-standard boot disk)
resource "google_compute_instance" "mongo_vm" {
  name         = var.mongo_vm_name
  machine_type = "e2-micro"
  zone         = var.zone
  tags         = ["mongo-server"]

  scheduling {
    provisioning_model          = "SPOT"
    instance_termination_action = "STOP"
    preemptible                 = true
    automatic_restart           = false
  }

  boot_disk {
    initialize_params {
      image = "ubuntu-os-cloud/ubuntu-2404-lts-amd64"
      size  = 15
      type  = "pd-standard"
    }
  }

  network_interface {
    network = "default"
    # No external access_config by default (internal VPC only for security & $0 IP cost)
  }

  metadata_startup_script = <<-EOT
    #!/bin/bash
    set -euo pipefail

    if ! command -v docker >/dev/null 2>&1; then
      apt-get update
      apt-get install -y docker.io
      systemctl enable --now docker
    fi

    MOUNT_DIR="/var/lib/mongodb-data"
    mkdir -p "$MOUNT_DIR"

    if ! docker ps -a --format '{{.Names}}' | grep -q '^mongodb$'; then
      docker run -d \
        --name mongodb \
        --restart unless-stopped \
        -p 27017:27017 \
        -v "$${MOUNT_DIR}:/data/db" \
        mongo:7.0
    fi
  EOT

  shielded_instance_config {
    enable_secure_boot          = true
    enable_vtpm                 = true
    enable_integrity_monitoring = true
  }

  depends_on = [google_project_service.services]
}

# Internal-only firewall rule allowing GKE pods to reach MongoDB on port 27017
resource "google_compute_firewall" "allow_gke_to_mongo" {
  name        = "allow-gke-to-mongo"
  network     = "default"
  direction   = "INGRESS"
  priority    = 1000
  target_tags = ["mongo-server"]
  source_ranges = [
    "10.0.0.0/8",
  ]

  allow {
    protocol = "tcp"
    ports    = ["27017"]
  }

  depends_on = [google_project_service.services]
}

# 3. Secret Manager empty secret containers (NEVER store secret values in Terraform)
resource "google_secret_manager_secret" "app_secrets" {
  for_each  = toset(var.secret_names)
  secret_id = each.value

  replication {
    auto {}
  }

  depends_on = [google_project_service.services]
}

# 4. Artifact Registry Docker repository
resource "google_artifact_registry_repository" "docker_repo" {
  location      = var.region
  repository_id = var.artifact_repo_name
  description   = "Docker repository for AISupportBot.API images"
  format        = "DOCKER"

  depends_on = [google_project_service.services]
}

# 5. GKE Autopilot cluster (first Autopilot cluster has the management fee waived)
resource "google_container_cluster" "autopilot" {
  name                = var.cluster_name
  location            = var.region
  enable_autopilot    = true
  deletion_protection = false

  release_channel {
    channel = "REGULAR"
  }

  secret_manager_config {
    enabled = true
  }

  depends_on = [google_project_service.services]
}

# 6. Grant the ai-support namespace default KSA access to Secret Manager via Workload Identity
resource "google_project_iam_member" "secret_accessor" {
  project = var.project_id
  role    = "roles/secretmanager.secretAccessor"
  member  = "principal://iam.googleapis.com/projects/${data.google_project.current.number}/locations/global/workloadIdentityPools/${var.project_id}.svc.id.goog/subject/ns/${var.k8s_namespace}/sa/default"

  depends_on = [google_container_cluster.autopilot]
}
