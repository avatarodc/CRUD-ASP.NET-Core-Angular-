import { Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Produit } from '../../models/produit.model';
import { ProduitService } from '../../services/produit.service';

@Component({
    selector: 'app-produit-list',
    templateUrl: './produit-list.component.html',
    styleUrls: ['./produit-list.component.css'],
    standalone: false
})
export class ProduitListComponent implements OnInit {
  produits: Produit[] = [];
  loading = true;
  errorMessage = '';
  successMessage = '';

  // Modal formulaire
  showFormModal = false;
  isEditMode = false;
  editingId?: number;
  form!: FormGroup;
  isSubmitting = false;
  formError = '';

  // Modal suppression
  showDeleteModal = false;
  deletingId?: number;
  deletingName = '';

  // Image upload
  currentImageUrl: string | null = null;
  imagePreview:    string | null = null;
  selectedFile:    File   | null = null;
  isLoadingImage   = false;
  isUploadingImage = false;
  imageError       = '';
  imageSuccess     = '';
  private fileInputEl:     HTMLInputElement | null = null;
  private objectUrlsToRevoke: string[] = [];

  constructor(
    private produitService: ProduitService,
    private fb: FormBuilder
  ) {}

  ngOnInit(): void {
    this.initForm();
    this.loadProduits();
  }

  private initForm(): void {
    this.form = this.fb.group({
      nom:         ['', [Validators.required, Validators.maxLength(100)]],
      description: [''],
      prix:        [null, [Validators.required, Validators.min(0.01)]],
      quantite:    [null, [Validators.required, Validators.min(0)]]
    });
  }

  loadProduits(): void {
    this.loading = true;
    this.produitService.getProduits().subscribe({
      next: (produits) => {
        this.produits = produits;
        this.errorMessage = '';
        this.loading = false;
      },
      error: (err: any) => {
        this.errorMessage = err.message;
        this.loading = false;
      }
    });
  }

  // ── Modal formulaire ─────────────────────────────────────────
  openCreateModal(): void {
    this.isEditMode = false;
    this.editingId = undefined;
    this.formError = '';
    this.form.reset({ nom: '', description: '', prix: null, quantite: null });
    this.showFormModal = true;
  }

  openEditModal(produit: Produit): void {
    this.isEditMode = true;
    this.editingId  = produit.id;
    this.formError  = '';
    this.form.patchValue(produit);
    this.showFormModal = true;

    this.selectedFile    = null;
    this.imagePreview    = null;
    this.imageError      = '';
    this.imageSuccess    = '';
    this.isUploadingImage = false;
    this.currentImageUrl = null;

    if (produit.imageUrl) {
      this.isLoadingImage = true;
      this.produitService.getImageBlob(produit.id).subscribe({
        next: url => {
          this.currentImageUrl = url;
          if (url) this.objectUrlsToRevoke.push(url);
          this.isLoadingImage = false;
        },
        error: () => { this.isLoadingImage = false; }
      });
    }
  }

  closeFormModal(): void {
    this.showFormModal = false;
    this.form.reset();
    this.formError = '';

    this.objectUrlsToRevoke.forEach(url => URL.revokeObjectURL(url));
    this.objectUrlsToRevoke = [];
    this.selectedFile    = null;
    this.imagePreview    = null;
    this.currentImageUrl = null;
    this.imageError      = '';
    this.imageSuccess    = '';
  }

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.isSubmitting = true;
    this.formError = '';
    const dto = this.form.value;

    const op = this.isEditMode
      ? this.produitService.updateProduit(this.editingId!, dto)
      : this.produitService.createProduit(dto);

    op.subscribe({
      next: () => {
        this.closeFormModal();
        this.successMessage = this.isEditMode ? 'Produit modifié avec succès' : 'Produit créé avec succès';
        this.isSubmitting = false;
        this.loading = true;
        this.loadProduits();
        setTimeout(() => this.successMessage = '', 3000);
      },
      error: (err: any) => {
        this.formError = err.message;
        this.isSubmitting = false;
      }
    });
  }

  // ── Image upload ─────────────────────────────────────────────
  onFileSelect(event: Event): void {
    this.fileInputEl = event.target as HTMLInputElement;
    const file = this.fileInputEl.files?.[0];
    this.imageError   = '';
    this.imageSuccess = '';

    if (!file) return;

    const ALLOWED = ['image/jpeg', 'image/png', 'image/gif', 'image/webp'];
    const MAX_MB  = 5;

    if (!ALLOWED.includes(file.type)) {
      this.imageError  = 'Type non supporté. Formats acceptés : JPG, PNG, GIF, WEBP.';
      this.selectedFile = null;
      this.imagePreview = null;
      this.fileInputEl.value = '';
      return;
    }

    if (file.size > MAX_MB * 1024 * 1024) {
      this.imageError  = `Fichier trop grand (${(file.size / 1024 / 1024).toFixed(1)} Mo). Maximum : ${MAX_MB} Mo.`;
      this.selectedFile = null;
      this.imagePreview = null;
      this.fileInputEl.value = '';
      return;
    }

    this.selectedFile = file;
    const reader = new FileReader();
    reader.onload = e => { this.imagePreview = e.target?.result as string; };
    reader.readAsDataURL(file);
  }

  onUploadImage(): void {
    if (!this.selectedFile || !this.editingId) return;

    this.isUploadingImage = true;
    this.imageError       = '';
    this.imageSuccess     = '';

    this.produitService.uploadImage(this.editingId, this.selectedFile).subscribe({
      next: () => {
        this.isUploadingImage = false;
        this.imageSuccess     = 'Image mise à jour avec succès.';
        this.selectedFile     = null;
        this.imagePreview     = null;
        if (this.fileInputEl) { this.fileInputEl.value = ''; }

        this.objectUrlsToRevoke.forEach(url => URL.revokeObjectURL(url));
        this.objectUrlsToRevoke = [];

        this.produitService.getImageBlob(this.editingId!).subscribe({
          next: url => {
            this.currentImageUrl = url;
            if (url) this.objectUrlsToRevoke.push(url);
          }
        });

        this.loading = true;
        this.loadProduits();
      },
      error: (err: any) => {
        this.isUploadingImage = false;
        this.imageError = err?.error?.message ?? err?.message ?? 'Erreur lors de l\'upload.';
      }
    });
  }

  // ── Modal suppression ─────────────────────────────────────────
  openDeleteModal(produit: Produit): void {
    this.deletingId = produit.id;
    this.deletingName = produit.nom;
    this.showDeleteModal = true;
  }

  closeDeleteModal(): void {
    this.deletingId = undefined;
    this.deletingName = '';
    this.showDeleteModal = false;
  }

  confirmDelete(): void {
    if (!this.deletingId) return;
    this.produitService.deleteProduit(this.deletingId).subscribe({
      next: () => {
        this.closeDeleteModal();
        this.successMessage = 'Produit supprimé avec succès';
        this.loading = true;
        this.loadProduits();
        setTimeout(() => this.successMessage = '', 3000);
      },
      error: (err: any) => {
        this.errorMessage = err.message;
        this.closeDeleteModal();
      }
    });
  }
}
